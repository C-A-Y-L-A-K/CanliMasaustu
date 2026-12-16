using System;
using System.Globalization;
using System.Windows.Markup;

namespace LiveDesktop.Core
{
    /// <summary>
    /// User interface language (Turkish / English). Texts are written side by side where they are used:
    /// <c>Lang.T("Türkçe", "English")</c> in code and <c>{c:T 'Türkçe', 'English'}</c> in XAML.
    /// Windows are rebuilt when the language changes, so a plain lookup at creation time is enough.
    /// </summary>
    static class Lang
    {
        /// <summary>True when the interface is in Turkish.</summary>
        public static bool Turkish { get; private set; }

        public static CultureInfo Culture { get { return new CultureInfo(Turkish ? "tr-TR" : "en-US"); } }

        /// <summary>Stored setting value: "tr", "en", or empty/null to follow the Windows display language.</summary>
        public static void Apply(string code)
        {
            if (code == "tr") Turkish = true;
            else if (code == "en") Turkish = false;
            else Turkish = SystemDefaultIsTurkish;
        }

        public static bool SystemDefaultIsTurkish
        {
            get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr"; }
        }

        public static string T(string turkish, string english) { return Turkish ? turkish : english; }

        public static string AppName { get { return T("Canlı Masaüstü", "Live Desktop"); } }
    }

    /// <summary>XAML text in both languages: <c>Text="{c:T 'Gizli cep', 'Hidden pocket'}"</c>.</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public class TExtension : MarkupExtension
    {
        public TExtension() { }
        public TExtension(string tr, string en) { Tr = tr; En = en; }

        [ConstructorArgument("tr")] public string Tr { get; set; }
        [ConstructorArgument("en")] public string En { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider) { return Lang.T(Tr, En); }
    }
}
