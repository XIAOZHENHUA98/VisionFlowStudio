using System;
using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static readonly Dictionary<string, string> ExtraZhToEn = BuildExtraTranslations();

        private static Dictionary<string, string> BuildExtraTranslations()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            AddMainWindowTranslations(map);
            AddRuntimeUiTranslations(map);
            AddManagementTranslations(map);
            AddToolTranslations(map);
            AddRuntimeMessageTranslations(map);
            return map;
        }

        private static void Add(IDictionary<string, string> map, string chinese, string english)
        {
            map[chinese] = english;
        }
    }
}
