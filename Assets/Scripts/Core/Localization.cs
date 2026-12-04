using System;
using System.Collections.Generic;

namespace StreetLegends.Core
{
    /// <summary>
    /// Two-language string table (English / Persian).
    /// Keys are stable identifiers; UI code never hard-codes user facing text.
    /// Persian strings are right-to-left by nature - the UI sets the alignment flag.
    /// </summary>
    public static class Localization
    {
        public static string CurrentLanguage { get; private set; } = "en";
        public static bool IsPersian => CurrentLanguage == "fa";

        public static event Action LanguageChanged;

        private static readonly Dictionary<string, (string en, string fa)> Table =
            new Dictionary<string, (string, string)>
            {
                ["menu.play"]          = ("PLAY", "بازی"),
                ["menu.free_drive"]    = ("FREE DRIVE", "رانندگی آزاد"),
                ["menu.racing"]        = ("RACING", "مسابقه"),
                ["menu.garage"]        = ("GARAGE", "گاراژ"),
                ["menu.upgrades"]      = ("UPGRADES", "ارتقاها"),
                ["menu.missions"]      = ("MISSIONS", "ماموریت‌ها"),
                ["menu.multiplayer"]   = ("MULTIPLAYER", "چندنفره"),
                ["menu.settings"]      = ("SETTINGS", "تنظیمات"),
                ["menu.quit"]          = ("QUIT", "خروج"),

                ["hud.speed"]          = ("KM/H", "کیلومتر/ساعت"),
                ["hud.gear"]           = ("GEAR", "دنده"),
                ["hud.nitro"]          = ("NITRO", "نیترو"),
                ["hud.drift"]          = ("DRIFT", "دریفت"),
                ["hud.camera"]         = ("CAMERA", "دوربین"),
                ["hud.pause"]          = ("PAUSE", "توقف"),
                ["hud.heat"]           = ("HEAT", "تعقیب"),

                ["pause.resume"]       = ("RESUME", "ادامه"),
                ["pause.restart"]      = ("RESTART", "شروع مجدد"),
                ["pause.settings"]     = ("SETTINGS", "تنظیمات"),
                ["pause.main_menu"]    = ("MAIN MENU", "منوی اصلی"),

                ["garage.select"]      = ("SELECT", "انتخاب"),
                ["garage.paint"]       = ("PAINT", "رنگ"),
                ["garage.rims"]        = ("RIMS", "رینگ"),
                ["garage.upgrade"]     = ("UPGRADE", "ارتقا"),
                ["garage.equipped"]    = ("EQUIPPED", "فعال"),

                ["mission.race"]       = ("SPEED RACE", "مسابقه سرعت"),
                ["mission.time"]       = ("TIME TRIAL", "مسابقه زمانی"),
                ["mission.drift"]      = ("DRIFT ATTACK", "دریفت"),
                ["mission.reward"]     = ("REWARD", "پاداش"),
                ["mission.complete"]   = ("MISSION COMPLETE", "ماموریت کامل شد"),
                ["mission.failed"]     = ("MISSION FAILED", "ماموریت ناموفق"),

                ["mp.requires_net"]    = ("REQUIRES ONLINE SESSION", "نیازمند اتصال آنلاین"),
                ["mp.not_configured"]  = ("NOT CONFIGURED", "پیکربندی نشده"),

                ["settings.language"]  = ("LANGUAGE", "زبان"),
                ["settings.quality"]   = ("GRAPHICS", "کیفیت گرافیک"),
                ["settings.sensitivity"]=("STEERING", "حساسیت فرمان"),
                ["settings.steering"]  = ("STEERING", "حساسیت فرمان"),
                ["settings.weather"]   = ("WEATHER", "آب‌وهوا"),
                ["settings.camerashake"] = ("CAMERA SHAKE", "لرزش دوربین"),
                ["settings.low"]       = ("LOW", "کم"),
                ["settings.medium"]    = ("MEDIUM", "متوسط"),
                ["settings.high"]      = ("HIGH", "زیاد"),
            };

        public static void Initialize(string language)
        {
            CurrentLanguage = language == "fa" ? "fa" : "en";
            LanguageChanged?.Invoke();
        }

        public static void SetLanguage(string language)
        {
            if (language == CurrentLanguage) return;
            CurrentLanguage = language == "fa" ? "fa" : "en";
            SaveSystem.Data.language = CurrentLanguage;
            SaveSystem.Save();
            LanguageChanged?.Invoke();
        }

        public static void ToggleLanguage() =>
            SetLanguage(IsPersian ? "en" : "fa");

        /// <summary>Returns the localized text for <paramref name="key"/>, falling back to the key itself.</summary>
        public static string Get(string key)
        {
            if (Table.TryGetValue(key, out var pair))
                return CurrentLanguage == "fa" ? pair.fa : pair.en;
            return key;
        }

        public static string Format(string key, params object[] args) =>
            string.Format(Get(key), args);

        /// <summary>Persian UI must read right-to-left; Latin UI reads left-to-right.</summary>
        public static UnityEngine.TextAnchor Mirror(UnityEngine.TextAnchor anchor)
        {
            if (!IsPersian) return anchor;
            switch (anchor)
            {
                case UnityEngine.TextAnchor.MiddleLeft: return UnityEngine.TextAnchor.MiddleRight;
                case UnityEngine.TextAnchor.MiddleRight: return UnityEngine.TextAnchor.MiddleLeft;
                case UnityEngine.TextAnchor.LowerLeft: return UnityEngine.TextAnchor.LowerRight;
                case UnityEngine.TextAnchor.LowerRight: return UnityEngine.TextAnchor.LowerLeft;
                case UnityEngine.TextAnchor.UpperLeft: return UnityEngine.TextAnchor.UpperRight;
                case UnityEngine.TextAnchor.UpperRight: return UnityEngine.TextAnchor.UpperLeft;
                default: return anchor;
            }
        }
    }
}
