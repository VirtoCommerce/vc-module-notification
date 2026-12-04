using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;
using Scriban.Syntax;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.LiquidRenderer;

public class LiquidTemplateRenderer : INotificationTemplateRenderer
{
    private readonly LiquidRenderOptions _options;
    private readonly Func<ITemplateLoader> _templateLoaderFactory;
    private readonly INotificationLayoutSearchService _notificationLayoutSearchService;

    public LiquidTemplateRenderer(
        IOptions<LiquidRenderOptions> options,
        Func<ITemplateLoader> templateLoaderFactory,
        INotificationLayoutSearchService notificationLayoutSearchService)
    {
        _options = options.Value;
        _templateLoaderFactory = templateLoaderFactory;
        _notificationLayoutSearchService = notificationLayoutSearchService;
    }

    public async Task<string> RenderAsync(NotificationRenderContext renderContext)
    {
        var templateContext = new LiquidTemplateContext()
        {
            EnableRelaxedMemberAccess = true,
            NewLine = Environment.NewLine,
            TemplateLoaderLexerOptions = new LexerOptions
            {
                Lang = _options.TemplateScriptLanguage,
                Mode = ScriptMode.Default,
            },
            LoopLimit = _options.LoopLimit,
        };

        var stringTemplate = renderContext.Template;

        if (renderContext.UseLayouts && string.IsNullOrEmpty(renderContext.LayoutId))
        {
            var layoutSearchResult = await _notificationLayoutSearchService.SearchAsync(new NotificationLayoutSearchCriteria() { IsDefault = true, Take = 1 });
            renderContext.LayoutId = layoutSearchResult.Results.FirstOrDefault()?.Id;
        }

        if (!string.IsNullOrEmpty(renderContext.LayoutId))
        {
            stringTemplate = IncludeLayout(stringTemplate, renderContext.LayoutId);
            templateContext.TemplateLoader = _templateLoaderFactory();
        }

        var scriptObject = AbstractTypeFactory<NotificationScriptObject>.TryCreateInstance();
        scriptObject.Language = renderContext.Language;
        scriptObject.Import(renderContext.Model);
        foreach (var customFilterType in _options.CustomFilterTypes)
        {
            scriptObject.Import(customFilterType);
        }
        templateContext.PushGlobal(scriptObject);

        var template = Template.ParseLiquid(stringTemplate);

        // Surface parse failures as a dedicated exception. Otherwise Scriban throws a generic
        // InvalidOperationException from RenderAsync, which callers cannot tell apart from a real fault.
        if (template.HasErrors)
        {
            throw new NotificationTemplateParseException(template.Messages.Select(x => x.ToString()));
        }

        return await RenderWithLimitsAsync(template, templateContext, renderContext.CancellationToken);
    }

    /// <summary>
    /// Renders with the configured time and output limits, so a template can't hold a thread or fill the memory.
    /// </summary>
    protected virtual async Task<string> RenderWithLimitsAsync(Template template, TemplateContext templateContext, CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_options.RenderTimeout > TimeSpan.Zero)
        {
            timeoutSource.CancelAfter(_options.RenderTimeout);
        }

        var output = new LimitedStringBuilderOutput(_options.MaxOutputLength);
        templateContext.PushOutput(output);
        templateContext.CancellationToken = timeoutSource.Token;

        try
        {
            await template.RenderAsync(templateContext);
        }
        catch (Exception ex) when (FindException<OutputLimitExceededException>(ex) != null)
        {
            throw new NotificationTemplateRenderException($"The rendered template is longer than {_options.MaxOutputLength} characters.", ex);
        }
        catch (Exception ex) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested &&
                                   (ex is ScriptAbortException || FindException<OperationCanceledException>(ex) != null))
        {
            throw new NotificationTemplateRenderException($"The template took longer than {_options.RenderTimeout} to render.", ex);
        }
        catch (ScriptAbortException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The template rendering was canceled.", ex, cancellationToken);
        }
        finally
        {
            templateContext.PopOutput();
        }

        cancellationToken.ThrowIfCancellationRequested();

        return output.ToString();
    }

    private static T FindException<T>(Exception exception) where T : Exception
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is T result)
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>
    /// Append 'include' directive to the end of a template string for force layout loader
    /// </summary>
    private static string IncludeLayout(string template, string layoutId)
    {
        var layout = $"{{{{include '{layoutId}'}}}}";
        var stringBuilder = new StringBuilder(template);
        stringBuilder.Append(layout);
        return stringBuilder.ToString();
    }
}
