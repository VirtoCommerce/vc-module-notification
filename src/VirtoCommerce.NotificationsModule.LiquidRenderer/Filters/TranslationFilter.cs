using System;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Scriban;
using Scriban.Syntax;
using VirtoCommerce.Platform.Core.Localizations;

namespace VirtoCommerce.NotificationsModule.LiquidRenderer.Filters
{
    public static class TranslationFilter
    {
        // The key comes from the template: a plain path is evaluated, and a regular expression must not run unbounded.
        private static readonly JsonSelectSettings _selectSettings = new() { RegexMatchTimeout = TimeSpan.FromMilliseconds(100) };

        public static string Translate(TemplateContext context, string key, string language = null)
        {
            var result = key;

            var translationService = (ITranslationService)context.GetValue(new ScriptVariableGlobal(nameof(NotificationScriptObject.TranslationService)));

            if (string.IsNullOrEmpty(language))
            {
                language = context.GetValue(new ScriptVariableGlobal(nameof(NotificationScriptObject.Language)))?.ToString();
            }
            
            var translation = translationService.GetTranslationDataForLanguage(language);
            if (translation != null)
            {
                result = TranslateKey(translation, key);
            }
            return result;
        }

        /// <summary>
        /// Characters of JSONPath filters, scripts and wildcards. A translation key is a path to one text, so a key with any of them,
        /// or with a deep scan (..), is not evaluated: the key is shown as written.
        /// </summary>
        private static readonly char[] _jsonPathOperators = ['?', '(', ')', '=', '~', '*', '@', '|', '&', '!', '<', '>'];

        private static bool IsPlainKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.IndexOfAny(_jsonPathOperators) < 0 && !key.Contains("..", StringComparison.Ordinal);
        }

        private static string TranslateKey(JObject translation, string key)
        {
            if (!IsPlainKey(key))
            {
                return key;
            }

            try
            {
                return (translation.SelectToken(key, _selectSettings) ?? key).ToString();
            }
            catch (RegexMatchTimeoutException)
            {
                return key;
            }
        }
    }
}
