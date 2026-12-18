using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using Newtonsoft.Json.Linq;
using Scriban.Runtime;
using VirtoCommerce.AssetsModule.Core.Assets;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.LiquidRenderer;
using VirtoCommerce.NotificationsModule.LiquidRenderer.Filters;
using VirtoCommerce.NotificationsModule.Tests.Model;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Localizations;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests
{
    public class LiquidTemplateRendererUnitTests
    {
        private readonly Mock<ITranslationService> _translationServiceMock;
        private readonly Mock<IBlobUrlResolver> _blobUrlResolverMock;
        private readonly Mock<INotificationLayoutService> _notificationLayoutServiceMock;
        private readonly LiquidTemplateRenderer _liquidTemplateRenderer;
        private readonly LiquidTemplateRenderer _defaultTemplateRenderer;

        public LiquidTemplateRendererUnitTests()
        {
            _translationServiceMock = new Mock<ITranslationService>();
            _blobUrlResolverMock = new Mock<IBlobUrlResolver>();
            _notificationLayoutServiceMock = new Mock<INotificationLayoutService>();

            var notificationLayoutSearchService = new Mock<INotificationLayoutSearchService>();
            notificationLayoutSearchService
                .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = new List<NotificationLayout>() });

            Func<ITemplateLoader> factory = () => new LayoutTemplateLoader(_notificationLayoutServiceMock.Object);
            _liquidTemplateRenderer = new LiquidTemplateRenderer(Options.Create(new LiquidRenderOptions
            {
                CustomFilterTypes = [typeof(UrlFilters), typeof(TranslationFilter), typeof(ArrayFilter)]
            }), factory, notificationLayoutSearchService.Object);

            _defaultTemplateRenderer = new LiquidTemplateRenderer(Options.Create(new LiquidRenderOptions
            {
                TemplateScriptLanguage = Scriban.Parsing.ScriptLang.Default,
                CustomFilterTypes = [typeof(UrlFilters), typeof(TranslationFilter), typeof(ArrayFilter)],
            }), factory, notificationLayoutSearchService.Object);


            //TODO
            if (!AbstractTypeFactory<NotificationScriptObject>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(NotificationScriptObject)))
            {
                AbstractTypeFactory<NotificationScriptObject>.RegisterType<NotificationScriptObject>()
                    .WithFactory(() => new NotificationScriptObject(_translationServiceMock.Object, _blobUrlResolverMock.Object));
            }
            else
            {
                AbstractTypeFactory<NotificationScriptObject>.OverrideType<NotificationScriptObject, NotificationScriptObject>()
                    .WithFactory(() => new NotificationScriptObject(_translationServiceMock.Object, _blobUrlResolverMock.Object));
            }
        }

        [Fact(Timeout = 30000)]
        public async Task Render_LoopsLongerThanRenderTimeout_Throws()
        {
            // Without the timeout the template takes 50 seconds
            var renderer = CreateRenderer(new LiquidRenderOptions { RenderTimeout = TimeSpan.FromMilliseconds(300) }, typeof(SlowTestFilter));
            var context = new NotificationRenderContext
            {
                Template = "{% for a in (1..1000) %}{{ 'x' | pause }}{% endfor %}",
            };

            await Assert.ThrowsAsync<NotificationTemplateRenderException>(() => renderer.RenderAsync(context));
        }

        [Fact(Timeout = 30000)]
        public async Task Render_OutputLongerThanLimit_Throws()
        {
            var renderer = CreateRenderer(new LiquidRenderOptions { MaxOutputLength = 1000 });
            var context = new NotificationRenderContext
            {
                Template = "{% for a in (1..2000) %}x{% endfor %}",
            };

            await Assert.ThrowsAsync<NotificationTemplateRenderException>(() => renderer.RenderAsync(context));
        }

        [Fact]
        public async Task Render_OutputWithinLimit_Rendered()
        {
            var renderer = CreateRenderer(new LiquidRenderOptions { MaxOutputLength = 1000 });
            var context = new NotificationRenderContext
            {
                Template = "{% for a in (1..1000) %}x{% endfor %}",
            };

            var result = await renderer.RenderAsync(context);

            Assert.Equal(1000, result.Length);
        }

        [Fact(Timeout = 30000)]
        public async Task Render_TranslateKeyWithBacktrackingRegex_ReturnsKeyWithoutHanging()
        {
            const string key = @"$..[?(@ =~ /^(\w+\s?)*$/)]";
            _translationServiceMock
                .Setup(x => x.GetTranslationDataForLanguage(It.IsAny<string>()))
                .Returns(JObject.FromObject(new { text = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!" }));
            var context = new NotificationRenderContext
            {
                Template = "{{ translation_key | translate: 'en' }}",
                Model = new TranslationKeyModel { TranslationKey = key },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);

            Assert.Equal(key, result);
        }

        [Fact]
        public async Task Render_ShippedResetPasswordTemplate_EncodesUrlInAttribute()
        {
            var template = await System.IO.File.ReadAllTextAsync(FindShippedTemplate("ResetPasswordEmailNotification_body.html"), TestContext.Current.CancellationToken);
            var context = new NotificationRenderContext
            {
                Template = template,
                Model = new Core.Types.ResetPasswordEmailNotification { Url = "https://shop.example/reset?a=1&b=\"><script>alert(1)</script>" },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);

            Assert.DoesNotContain("<script>", result);
            Assert.Contains("href=\"https://shop.example/reset?a=1&amp;b=&quot;&gt;&lt;script&gt;", result);
        }

        private static string FindShippedTemplate(string fileName)
        {
            for (var directory = new System.IO.DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                var path = System.IO.Path.Combine(directory.FullName, "src", "VirtoCommerce.NotificationsModule.Web", "NotificationTemplates", fileName);
                if (System.IO.File.Exists(path))
                {
                    return path;
                }
            }

            throw new System.IO.FileNotFoundException(fileName);
        }

        public class TranslationKeyModel
        {
            public string TranslationKey { get; set; }
        }

        public static class SlowTestFilter
        {
            public static string Pause(string value)
            {
                System.Threading.Thread.Sleep(50);
                return value;
            }
        }

        private LiquidTemplateRenderer CreateRenderer(LiquidRenderOptions options, params Type[] extraFilterTypes)
        {
            var layoutSearchService = new Mock<INotificationLayoutSearchService>();
            layoutSearchService
                .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = new List<NotificationLayout>() });

            options.CustomFilterTypes = [typeof(UrlFilters), typeof(TranslationFilter), typeof(ArrayFilter), .. extraFilterTypes];

            return new LiquidTemplateRenderer(Options.Create(options), () => new LayoutTemplateLoader(_notificationLayoutServiceMock.Object), layoutSearchService.Object);
        }

        [Theory, MemberData(nameof(TranslateData))]
        public async Task Render_TranslateEnglish(string language, JObject jObject)
        {
            //Arrange
            _translationServiceMock.Setup(x => x.GetTranslationDataForLanguage(language)).Returns(jObject);
            var context = new NotificationRenderContext
            {
                Template = "{{ 'order.subject1' | translate: \"" + language + "\" }} test",
            };

            //Act
            var result = await _liquidTemplateRenderer.RenderAsync(context);

            //Assert
            Assert.Equal("subj test", result);
        }

        [Theory]
        [InlineData("$..[?(@ =~ /a/ || @ =~ /b/ || @ =~ /c/)]")]
        [InlineData("$..subject1")]
        [InlineData("order.*")]
        [InlineData("$.order[?(@.subject1 == 'subj')]")]
        public async Task Render_TranslateKeyWithJsonPathOperators_IsNotEvaluated(string key)
        {
            // A translation key is a path to one text; filters, wildcards and deep scans are not evaluated
            _translationServiceMock
                .Setup(x => x.GetTranslationDataForLanguage("en"))
                .Returns(JObject.FromObject(new { order = new { subject1 = "subj" } }));
            var context = new NotificationRenderContext
            {
                Template = "{{ key | translate: 'en' }}",
                Model = new { Key = key },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);

            Assert.Equal(key, result);
        }

        [Theory]
        [InlineData("order.subject1")]
        [InlineData("$.order.subject1")]
        [InlineData("order['subject1']")]
        public async Task Render_TranslatePlainKey_IsTranslated(string key)
        {
            _translationServiceMock
                .Setup(x => x.GetTranslationDataForLanguage("en"))
                .Returns(JObject.FromObject(new { order = new { subject1 = "subj" } }));
            var context = new NotificationRenderContext
            {
                Template = "{{ key | translate: 'en' }}",
                Model = new { Key = key },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);

            Assert.Equal("subj", result);
        }

        [Fact]
        public async Task Render_LanguageIsEmptyString()
        {
            //Arrange
            var obj = new LiquidTestNotification { Order = new CustomerOrder { Number = "123", Status = "New" } };
            var body = "Your order 123 changed status to New.";
            var jObject = JObject.FromObject(new { body });
            _translationServiceMock.Setup(x => x.GetTranslationDataForLanguage(string.Empty)).Returns(jObject);

            var context = new NotificationRenderContext
            {
                Template = "{{ 'body' | translate }}",
                Model = obj,
                Language = string.Empty,
            };

            //Act
            var result = await _liquidTemplateRenderer.RenderAsync(context);

            //Assert
            Assert.Equal("Your order 123 changed status to New.", result);
        }

        [Fact]
        public async Task Render_GetCurrentYear()
        {
            //Arrange
            var context = new NotificationRenderContext
            {
                Template = "{{created_date | date.to_string '%Y' }}",
                Model = new { CreatedDate = DateTime.UtcNow },
            };

            //Act
            var result = await _liquidTemplateRenderer.RenderAsync(context);

            //Assert
            Assert.Equal(DateTime.UtcNow.Year.ToString(), result);
        }

        [Fact]
        public async Task Render_GetAssetUrl()
        {
            //Arrange
            _blobUrlResolverMock.Setup(x => x.GetAbsoluteUrl(It.IsAny<string>())).Returns("http://localhost:10645/assets/1.svg");
            var context = new NotificationRenderContext
            {
                Template = "test {{ '1.svg' | asset_url }}",
            };

            //Act
            var result = await _liquidTemplateRenderer.RenderAsync(context);

            //Assert
            Assert.Equal("test http://localhost:10645/assets/1.svg", result);
        }

        [Fact]
        public async Task RenderAsync_ContextHasLayoutId_LayoutRendered()
        {
            var layoutId = Guid.NewGuid().ToString();

            var layout = new NotificationLayout
            {
                Id = layoutId,
                Template = "header {{content}} footer",
            };

            _notificationLayoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.FirstOrDefault() == layoutId), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([layout]);

            var context = new NotificationRenderContext
            {
                Template = "{% capture content %}test_content{% endcapture %}",
                LayoutId = layoutId,
                Model = new { Language = "en-US" },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);
            Assert.Equal("header test_content footer", result);
        }

        [Fact]
        public async Task RenderAsync_ContextHasLayoutId_Conditions_LayoutRendered_Default()
        {
            var layoutId = Guid.NewGuid().ToString();

            var layout = new NotificationLayout
            {
                Id = layoutId,
                Template = "header {{content}} {{ if language == 'en-US' }}en-US template{{ else }}other template{{ end }} footer",
            };

            _notificationLayoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.FirstOrDefault() == layoutId), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([layout]);

            var context = new NotificationRenderContext
            {
                Template = "{% capture content %} {% if language == 'en-US' %} en-US content {% else %} other content {% endif %} {% endcapture %}",
                LayoutId = layoutId,
                UseLayouts = true,
                Model = new { Language = "en-US" },
            };

            var result = await _defaultTemplateRenderer.RenderAsync(context);
            Assert.Equal("header   en-US content   en-US template footer", result);
        }

        [Fact]
        public async Task RenderAsync_ContextHasLayoutId_Conditions_LayoutRendered_Liquid()
        {
            var layoutId = Guid.NewGuid().ToString();

            var layout = new NotificationLayout
            {
                Id = layoutId,
                Template = "header {{content}} {% if currency == 'en-US' %}en-US template{% else %}other template{% endif %} footer",
            };

            _notificationLayoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.FirstOrDefault() == layoutId), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([layout]);

            var context = new NotificationRenderContext
            {
                Template = "{% capture content %} {% if currency == 'en-US' %} en-US content {% else %} other content {% endif %} {% endcapture %}",
                LayoutId = layoutId,
                UseLayouts = true,
                Model = new { Currency = "en-US" },
            };

            var result = await _liquidTemplateRenderer.RenderAsync(context);
            Assert.Equal("header   en-US content   en-US template footer", result);
        }

        [Theory]
        [InlineData("Group", "==", "Group2", "Item2", "Item4")]
        [InlineData("Group", "!=", "Group22", "Item1", "Item4")]
        [InlineData("Value", ">", "2", "Item3", "Item5")]
        [InlineData("Value", ">=", "2", "Item2", "Item5")]
        [InlineData("Value", "<", "4", "Item1", "Item3")]
        [InlineData("Value", "<=", "4", "Item1", "Item4")]
        [InlineData("Group", "contains", "2", "Item2", "Item5")]
        public async Task RenderAsync_FilterArray(string propertyName, string operationName, string propertyValue, string expectedFirstName, string expectedLastName)
        {
            var filter = $"'{propertyName}' '{operationName}' '{propertyValue}'";

            var context = new NotificationRenderContext
            {
                Template = "{{ filtered = items | where: " + filter + " }}" +
                           "{{ first_item = filtered | array.first }}" +
                           "{{ last_item = filtered | array.last }}" +
                           "First: {{ first_item.name }}, Last: {{ last_item.name }}",
                Model = new
                {
                    Items = new[]
                    {
                        new { Group = "Group1", Name = "Item1", Value = 1 },
                        new { Group = "Group2", Name = "Item2", Value = 2 },
                        new { Group = "Group2", Name = "Item3", Value = 3 },
                        new { Group = "Group2", Name = "Item4", Value = 4 },
                        new { Group = "Group22", Name = "Item5", Value = 5 },
                    }
                },
            };

            var expectedResult = $"First: {expectedFirstName}, Last: {expectedLastName}";

            var result = await _liquidTemplateRenderer.RenderAsync(context);
            Assert.Equal(expectedResult, result);
        }

        [Fact]
        public async Task RenderAsync_LayoutIdNotInDb_PredefinedLayoutFromServiceUsed()
        {
            // Arrange — service returns the predefined layout (resolution happens in the service layer)
            const string layoutName = "TestLayout";

            var layoutServiceMock = new Mock<INotificationLayoutService>();
            layoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.Contains(layoutName)), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([new NotificationLayout { Id = layoutName, Name = layoutName, Template = "header {{content}} footer", IsPredefined = true }]);

            var searchServiceMock = new Mock<INotificationLayoutSearchService>();
            searchServiceMock
                .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = new List<NotificationLayout>() });

            Func<ITemplateLoader> factory = () => new LayoutTemplateLoader(layoutServiceMock.Object);
            var renderer = new LiquidTemplateRenderer(
                Options.Create(new LiquidRenderOptions { CustomFilterTypes = [typeof(UrlFilters)] }),
                factory,
                searchServiceMock.Object);

            var context = new NotificationRenderContext
            {
                Template = "{% capture content %}test_content{% endcapture %}",
                LayoutId = layoutName,
            };

            // Act
            var result = await renderer.RenderAsync(context);

            // Assert
            Assert.Equal("header test_content footer", result);
        }

        [Fact]
        public async Task RenderAsync_UseLayouts_NoDefaultInDb_PredefinedDefaultLayoutFromSearchServiceUsed()
        {
            // Arrange — search service returns the predefined default layout (resolution happens in the service layer)
            const string layoutName = "DefaultLayout";

            var layoutServiceMock = new Mock<INotificationLayoutService>();
            layoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.Contains(layoutName)), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([new NotificationLayout { Id = layoutName, Name = layoutName, Template = "header {{content}} footer", IsDefault = true, IsPredefined = true }]);

            var searchServiceMock = new Mock<INotificationLayoutSearchService>();
            searchServiceMock
                .Setup(x => x.SearchAsync(It.Is<NotificationLayoutSearchCriteria>(c => c.IsDefault == true), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult
                {
                    Results = [new NotificationLayout { Id = layoutName, Name = layoutName, IsDefault = true, IsPredefined = true }]
                });

            Func<ITemplateLoader> factory = () => new LayoutTemplateLoader(layoutServiceMock.Object);
            var renderer = new LiquidTemplateRenderer(
                Options.Create(new LiquidRenderOptions { CustomFilterTypes = [typeof(UrlFilters)] }),
                factory,
                searchServiceMock.Object);

            var context = new NotificationRenderContext
            {
                Template = "{% capture content %}test_content{% endcapture %}",
                UseLayouts = true,
            };

            // Act
            var result = await renderer.RenderAsync(context);

            // Assert
            Assert.Equal("header test_content footer", result);
        }

        public static IEnumerable<object[]> TranslateData
        {
            get
            {
                return
                [
                    ["en", JObject.FromObject(new { order = new { subject1 = "subj" } })],
                    [null, JObject.FromObject(new { order = new { subject1 = "subj" } })]
                ];
            }
        }
    }

    public class LiquidTestNotification
    {
        public string RecipientOutletId { get; set; }
        public string RecipientUserId { get; set; }
        public string RecipientUserName { get; set; }
        public string RecipientLanguage { get; set; }
        public CustomerOrder Order { get; set; }
    }
}
