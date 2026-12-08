using System;
using System.Collections.Generic;
using Scriban.Parsing;
using VirtoCommerce.NotificationsModule.Core;

namespace VirtoCommerce.NotificationsModule.LiquidRenderer;

public class LiquidRenderOptions
{
    public const int DefaultMaxOutputLength = 10_485_760;

    public HashSet<Type> CustomFilterTypes { get; set; } = new HashSet<Type>();

    public int LoopLimit { get; set; } = ModuleConstants.DefaultLiquidRendererLoopLimit;
    /// <summary>
    /// Defines the language the parser should use for layouts.
    /// </summary>
    public ScriptLang TemplateScriptLanguage { get; set; } = ScriptLang.Liquid;

    /// <summary>
    /// Maximum time one template may take to render. <see cref="TimeSpan.Zero"/> turns the limit off.
    /// </summary>
    public TimeSpan RenderTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Maximum length of the rendered text in characters. 0 turns the limit off.
    /// </summary>
    public int MaxOutputLength { get; set; } = DefaultMaxOutputLength;
}
