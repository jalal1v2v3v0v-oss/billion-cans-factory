using System.Text.RegularExpressions;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Bilingual UI strings (English + Arabic). Arabic strings are
    /// stored in logical order and shaped at display time by
    /// <see cref="ArabicText"/>, because legacy Unity Text does not
    /// shape Arabic letters or do bidi reordering. Every public member
    /// returns the string for the current <see cref="GameSettings.Language"/>.
    /// </summary>
    public static class Strings
    {
        public static bool Arabic => GameSettings.IsArabic;

        private static string T(string en, string ar) => Arabic ? ArabicText.Display(ar, true) : en;

        // ---------- Main menu ----------
        public static string Title => T("Billion Cans Factory 3D", "مصنع المليار علبة ثلاثي الأبعاد");
        public static string Tagline => T("Collect. Sort. Wash. Crush. Pack. Sell. — 1,000,000,000 cans.",
            "اجمع. صنّف. اغسل. اسحق. عبّئ. بِع. — 1,000,000,000 علبة.");
        public static string NewGame => T("New Game", "لعبة جديدة");
        public static string Continue => T("Continue", "متابعة");
        public static string Settings => T("Settings", "الإعدادات");
        public static string Version => T("v1.0 — Mobile only (Android + iOS)", "v1.0 — للهواتف فقط (أندرويد + آيفون)");
        /// <summary>Language toggle button: shows the OTHER language.</summary>
        public static string LanguageButton => Arabic ? "EN" : ArabicText.Display("عربي", true);
        public static string LanguageName => T("English", "العربية");

        // ---------- HUD ----------
        // Batch A: K/M/B/T display formatting (values stay int64).
        public static string Num(long n) => Cans.CanCounterService.FormatShort(n);
        public static string Coins(long n) => Arabic
            ? ArabicText.Display($"{Num(n)} عملة", true) : $"{Num(n)} coins";
        public static string Bag(long carried, long capacity) =>
            T($"Bag: {carried}/{capacity}", $"الحقيبة: {carried}/{capacity}");
        public static string Goal(string processed, string total, float pct) =>
            T($"Goal: {processed} / {total} ({pct:F4}%)", $"الهدف: {processed} / {total} ({pct:F4}%)");
        public static string Processed(string total) =>
            T($"Processed: {total} / 1.0B", $"المعالجة: {total} / 1.0B");
        public static string Mission(string name, long progress, long target) =>
            T($"{name}  {progress}/{target}", $"{name}  {progress}/{target}");
        public static string Paused => T("Paused", "إيقاف مؤقت");
        public static string Pause => T("Pause", "إيقاف");
        public static string Resume => T("Resume", "استئناف");
        public static string Set => T("Set", "ضبط");
        public static string Shop => T("Shop", "المتجر");
        public static string MoveLabel => T("Move", "للحركة");
        public static string Use => T("USE", "استخدام");
        public static string Jump => T("Jump", "اقفز");
        public static string Run => T("Run", "اركض");
        public static string Drop => T("Drop", "أسقط");

        /// <summary>Mission display name in LOGICAL order (shaping happens once, in <see cref="Mission"/>).</summary>
        public static string MissionName(string missionId) => missionId switch
        {
            "collect_5" => Arabic ? "اجمع 5 علب" : "Collect 5 cans",
            "sell_5" => Arabic ? "بِع 5 علب" : "Sell 5 cans",
            "earn_20" => Arabic ? "اربح 20 عملة" : "Earn 20 coins",
            "feed_10" => Arabic ? "أدخل 10 علب في الفرازة" : "Feed the sorter",
            "buy_upgrade" => Arabic ? "اشترِ ترقية" : "Buy an upgrade",
            "unlock_zone" => Arabic ? "افتح الساحة الجنوبية" : "Open the South Yard",
            "earn_200" => Arabic ? "اربح 200 عملة" : "Earn 200 coins",
            "process_100" => Arabic ? "عالج 100 علبة" : "Process 100 cans",
            "earn_1000" => Arabic ? "اربح 1000 عملة" : "Earn 1000 coins",
            "hire_worker" => Arabic ? "وظّف عاملاً" : "Hire a worker",
            "unlock_east" => Arabic ? "افتح الساحة الشرقية" : "Open the East Yard",
            "process_500" => Arabic ? "عالج 500 علبة" : "Process 500 cans",
            "earn_5000" => Arabic ? "اربح 5000 عملة" : "Earn 5000 coins",
            "unlock_west" => Arabic ? "افتح الساحة الغربية" : "Open the West Yard",
            "unlock_north" => Arabic ? "افتح الساحة الشمالية" : "Open the North Yard",
            _ => missionId,
        };

        // ---------- Interaction prompts ----------
        public static string Prompt(string englishLabel)
        {
            if (string.IsNullOrEmpty(englishLabel)) return string.Empty;
            if (!Arabic) return englishLabel;
            if (englishLabel.StartsWith("Check "))
                return T(englishLabel, "افحص " + MachineName(englishLabel.Substring(6)));
            if (englishLabel.StartsWith("Upgrade ") &&
                englishLabel.Contains(" Lv "))
            {
                // "Upgrade Sorter Lv 2"
                string rest = englishLabel.Substring("Upgrade ".Length);
                int lv = rest.LastIndexOf(" Lv ");
                string machine = rest.Substring(0, lv);
                string level = rest.Substring(lv + 4);
                return T(englishLabel,
                    "طوّر " + MachineName(machine) + " — مستوى " + level);
            }
            if (englishLabel.StartsWith("Unlock ") && englishLabel.Contains(" — "))
            {
                // "Unlock South Yard — 300 coins" / "Unlock East Yard — 1000 coins"
                string rest = englishLabel.Substring("Unlock ".Length);
                int dash = rest.IndexOf(" — ");
                string zone = rest.Substring(0, dash);
                string cost = rest.Substring(dash + 3).Replace("coins", "عملة");
                return T(englishLabel, "افتح " + ZoneNameByDisplay(zone) + " — " + cost);
            }
            if (englishLabel.EndsWith(" (open)"))
            {
                string zone = englishLabel.Substring(0, englishLabel.Length - " (open)".Length);
                return T(englishLabel, ZoneNameByDisplay(zone) + " (مفتوحة)");
            }
            return englishLabel switch
            {
                "Pick up can" => T(englishLabel, "التقط علبة"),
                "Sell cans" => T(englishLabel, "بِع العلب"),
                "Feed cans into sorter" => T(englishLabel, "أدخل العلب في الفرازة"),
                "Feed sorter / upgrade" => T(englishLabel, "غذِّ الفرازة / طوّرها"),
                "Sell packed cans" => T(englishLabel, "بِع العلب المعبأة"),
                "Sell packed / upgrade" => T(englishLabel, "بِع المعبأة / طوّر المغلّفة"),
                "Store packed cans" => T(englishLabel, "خزّن العلب المعبأة على منصات"),
                "Call sales truck" => T(englishLabel, "استدعِ شاحنة البيع"),
                _ => englishLabel,
            };
        }

        /// <summary>Machine display name in LOGICAL order (shaping happens once, at display).</summary>
        public static string MachineName(string englishName) => englishName switch
        {
            "Sorter" => Arabic ? "الفرازة" : "Sorter",
            "Conveyor" => Arabic ? "الحزام" : "Conveyor",
            "Washer" => Arabic ? "الغسالة" : "Washer",
            "Dryer" => Arabic ? "المجفف" : "Dryer",
            "Recycle" => Arabic ? "التدوير" : "Recycle",
            "Crusher" => Arabic ? "الكسارة" : "Crusher",
            "Packer" => Arabic ? "المغلّفة" : "Packer",
            _ => englishName,
        };

        /// <summary>Zone display name in LOGICAL order, by zone id.</summary>
        public static string ZoneName(string zoneId) => zoneId switch
        {
            "south_yard" => Arabic ? "الساحة الجنوبية" : "South Yard",
            "east_yard" => Arabic ? "الساحة الشرقية" : "East Yard",
            "west_yard" => Arabic ? "الساحة الغربية" : "West Yard",
            "north_yard" => Arabic ? "الساحة الشمالية" : "North Yard",
            _ => zoneId,
        };

        private static string ZoneNameByDisplay(string englishName) => englishName switch
        {
            "South Yard" => "الساحة الجنوبية",
            "East Yard" => "الساحة الشرقية",
            "West Yard" => "الساحة الغربية",
            "North Yard" => "الساحة الشمالية",
            _ => englishName,
        };

        /// <summary>Gate toast: what is still missing to unlock a zone.</summary>
        public static string ZoneNeeds(string zoneId, long missingCoins, long missingProcessed)
        {
            string needEn = string.Empty;
            string needAr = string.Empty;
            if (missingCoins > 0)
            {
                needEn += $"{missingCoins} more coins";
                needAr += $"{missingCoins} عملة إضافية";
            }
            if (missingProcessed > 0)
            {
                if (needEn.Length > 0) { needEn += " and "; needAr += " و"; }
                needEn += $"{missingProcessed} more processed cans";
                needAr += $"{missingProcessed} علبة معالجة إضافية";
            }
            // Both zero = only the previous yard is missing
            // (West needs East, North needs West).
            if (needEn.Length == 0)
                return T($"{ZoneName(zoneId)} needs the previous yard opened first.",
                    $"{ZoneName(zoneId)} تحتاج إلى فتح الساحة السابقة أولاً.");
            return T($"{ZoneName(zoneId)} needs {needEn}.",
                $"{ZoneName(zoneId)} تحتاج إلى {needAr}.");
        }

        /// <summary>Gate toast: zone just unlocked.</summary>
        public static string ZoneUnlocked(string zoneId) =>
            T($"{ZoneName(zoneId)} unlocked! A richer pile awaits.",
                $"تم فتح {ZoneName(zoneId)}! كومة أغنى بانتظارك.");

        // ---------- Shop ----------
        public static string ShopTitle => T("Shop — Upgrades", "المتجر — الترقيات");
        public static string Buy => T("Buy", "شراء");
        public static string Level(int level, int max) => T($"Lv {level}/{max}", $"مستوى {level}/{max}");
        public static string Cost(long cost) => Arabic
            ? ArabicText.Display($"{Num(cost)} عملة", true) : $"{Num(cost)} coins";
        public static string Max => T("MAX", "الأقصى");

        /// <summary>Upgrade display name in LOGICAL order (shaping happens once, at display).</summary>
        public static string UpgradeName(string upgradeId) => upgradeId switch
        {
            "bag_capacity" => Arabic ? "حقيبة أكبر" : "Bigger Bag",
            "move_speed" => Arabic ? "أرجل أسرع" : "Faster Legs",
            "processing_speed" => Arabic ? "آلات أسرع" : "Faster Machines",
            "machine_capacity" => Arabic ? "مخازن أكبر" : "Bigger Buffers",
            "conveyor_speed" => Arabic ? "أحزمة أسرع" : "Faster Belts",
            "sell_price" => Arabic ? "أسعار أفضل" : "Better Prices",
            "hire_worker" => Arabic ? "توظيف عامل" : "Hire Worker",
            "worker_speed" => Arabic ? "سرعة العمال" : "Worker Speed",
            "worker_carry" => Arabic ? "حقائب العمال" : "Worker Bags",
            "cart" => Arabic ? "عربة يد" : "Push Cart",
            _ => upgradeId,
        };

        /// <summary>Upgrade name shaped for direct display (Batch A fix:
        /// shop rows assigned the LOGICAL name unshaped, so Arabic
        /// rendered reversed/disconnected).</summary>
        public static string UpgradeNameDisplay(string upgradeId) =>
            Arabic ? ArabicText.Display(UpgradeName(upgradeId), true)
                   : UpgradeName(upgradeId);

        public static string UpgradeEffect(UpgradeDefinition def) => def.kind switch
        {
            UpgradeKind.BagCapacity => T($"+{(int)def.effectPerLevel} bag slots / level",
                $"+{(int)def.effectPerLevel} خانات / مستوى"),
            UpgradeKind.MoveSpeed => T($"+{def.effectPerLevel} m/s / level",
                $"+{def.effectPerLevel} م/ث / مستوى"),
            UpgradeKind.ProcessingSpeed => T($"+{def.effectPerLevel * 100f:F0}% machine speed / level",
                $"+{def.effectPerLevel * 100f:F0}% سرعة الآلات / مستوى"),
            UpgradeKind.MachineCapacity => T($"+{(int)def.effectPerLevel} buffer slots / level",
                $"+{(int)def.effectPerLevel} خانة تخزين / مستوى"),
            UpgradeKind.ConveyorSpeed => T($"+{def.effectPerLevel * 100f:F0}% belt speed / level",
                $"+{def.effectPerLevel * 100f:F0}% سرعة الأحزمة / مستوى"),
            UpgradeKind.SellPrice => T($"+{def.effectPerLevel * 100f:F0}% sell price / level",
                $"+{def.effectPerLevel * 100f:F0}% سعر البيع / مستوى"),
            UpgradeKind.WorkerCount => T("+1 worker carries cans to the sorter",
                "+1 عامل ينقل العلب إلى الفرازة"),
            UpgradeKind.WorkerSpeed => T($"+{def.effectPerLevel * 100f:F0}% worker speed / level",
                $"+{def.effectPerLevel * 100f:F0}% سرعة العمال / مستوى"),
            UpgradeKind.WorkerCarry => T($"+{(int)def.effectPerLevel} cans per worker trip",
                $"+{(int)def.effectPerLevel} علبة في كل رحلة عامل"),
            UpgradeKind.Cart => T($"+{(int)def.effectPerLevel} carry capacity",
                $"+{(int)def.effectPerLevel} سعة حمل"),
            _ => string.Empty,
        };

        // ---------- Settings ----------
        public static string SettingsTitle => T("Settings", "الإعدادات");
        public static string TouchSensitivity => T("Touch Sensitivity", "حساسية اللمس");
        public static string Volume => T("Volume", "الصوت");
        public static string InvertCameraY => T("Invert camera Y", "عكس الكاميرا عمودياً");
        public static string Haptics => T("Haptics", "الاهتزاز");
        public static string CameraShake => T("Camera shake", "اهتزاز الكاميرا");
        public static string MuteAllSound => T("Mute all sound", "كتم كل الأصوات");
        public static string Music => T("Music", "الموسيقى");
        public static string Quality => T("Quality", "الجودة");
        public static string QualityLow => T("Low", "منخفضة");
        public static string QualityMedium => T("Medium", "متوسطة");
        public static string QualityHigh => T("High", "عالية");
        public static string Language => T("Language", "اللغة");
        public static string FrameRate => T("Frame rate", "معدل الإطارات");

        // ---------- Batch A: stats + golden can ----------
        public static string Stats => T("Stats", "إحصائيات");
        public static string StatsTitle => T("Statistics", "الإحصائيات");
        public static string StatCollected(long n) =>
            T($"Cans collected: {Num(n)}", $"علب جُمعت: {Num(n)}");
        public static string StatProcessed(long n) =>
            T($"Cans processed: {Num(n)}", $"علب عولجت: {Num(n)}");
        public static string StatEarned(long n) =>
            T($"Coins earned: {Num(n)}", $"عملات رُبحت: {Num(n)}");
        public static string StatBalance(long n) =>
            T($"Coins now: {Num(n)}", $"العملات الآن: {Num(n)}");
        public static string StatWorkers(int n) =>
            T($"Workers: {n}", $"العمال: {n}");
        public static string StatPlaytime(string hms) =>
            T($"Play time: {hms}", $"وقت اللعب: {hms}");
        public static string StatGoal(string pct) =>
            T($"Billion goal: {pct}%", $"هدف المليار: {pct}%");
        public static string GoldenCanAppeared =>
            T("A golden can appeared on a pile!", "ظهرت علبة ذهبية فوق كومة!");
        public static string GoldenCanCollected =>
            T("Golden can! Sell prices x2 for 30 seconds!",
                "علبة ذهبية! أسعار البيع ×2 لمدة 30 ثانية!");
        public static string GoldenTimer(int seconds) =>
            T($"x2 prices: {seconds}s", $"الأسعار ×2: {seconds} ث");

        // ---------- Batch B: monument, special orders, daily quests ----------
        /// <summary>Material display name in LOGICAL order.</summary>
        public static string MaterialName(int material) => material switch
        {
            1 => Arabic ? "ألمنيوم" : "Aluminum",
            2 => Arabic ? "زجاج" : "Glass",
            3 => Arabic ? "مختلط" : "Mixed",
            4 => Arabic ? "ملونة" : "Coloured",
            5 => Arabic ? "تالفة" : "Damaged",
            _ => Arabic ? "بلاستيك" : "Plastic",
        };

        public static string OrderTitle => T("Special order", "طلب خاص");
        public static string OrderCard(string materialLogical, long progress,
            long target, int secondsLeft, long reward) =>
            T($"Sell {target} {materialLogical} cans  {progress}/{target}\n" +
              $"Bonus +{reward} coins   {secondsLeft}s left",
              $"بِع {target} علبة {materialLogical}  {progress}/{target}\n" +
              $"مكافأة +{reward} عملة   بقي {secondsLeft} ث");
        public static string OrderNew(string materialLogical, long target,
            long reward) =>
            T($"Special order: sell {target} {materialLogical} cans for a +{reward} coin bonus!",
                $"طلب خاص: بِع {target} علبة {materialLogical} لمكافأة +{reward} عملة!");
        public static string OrderDone(long reward) =>
            T($"Special order complete! +{reward} coins.",
                $"اكتمل الطلب الخاص! +{reward} عملة.");
        public static string OrderExpired =>
            T("The special order expired.", "انتهت مهلة الطلب الخاص.");
        public static string MonumentMilestone(string processed) =>
            T($"Billion Monument milestone: {processed} cans processed!",
                $"مرحلة جديدة في نصب المليار: عولجت {processed} علبة!");

        public static string DailyQuestsTitle =>
            T("Daily quests", "المهام اليومية");
        public static string QuestCollect(long progress, long target,
            long reward, bool done) =>
            T($"Daily: collect {target} cans  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}",
                $"يومية: اجمع {target} علبة  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}");
        public static string QuestEarn(long progress, long target,
            long reward, bool done) =>
            T($"Daily: earn {target} coins  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}",
                $"يومية: اربح {target} عملة  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}");
        public static string QuestProcess(long progress, long target,
            long reward, bool done) =>
            T($"Daily: process {target} cans  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}",
                $"يومية: عالج {target} علبة  {progress}/{target}  (+{reward}){(done ? " ✓" : "")}");
        public static string QuestDone(long reward) =>
            T($"Daily quest complete! +{reward} coins.",
                $"اكتملت مهمة يومية! +{reward} عملة.");

        // ---------- Batch D: truck, worker types, prestige ----------
        public static string StoredCans(long cans, long pallets, long stored) =>
            T($"Stored {cans} cans. Pallets ready: {pallets} ({stored} cans in storage).",
                $"تم تخزين {cans} علبة. المنصات الجاهزة: {pallets} ({stored} علبة في المخزون).");
        public static string NothingToStore(long stored, long needed) =>
            T($"No packed cans to store yet. Storage: {stored}/{needed} cans for one pallet.",
                $"لا علب معبأة للتخزين بعد. المخزون: {stored}/{needed} علبة لمنصة واحدة.");
        public static string TruckCalled =>
            T("Sales truck called — it is on its way!",
                "تم استدعاء شاحنة البيع — إنها في الطريق!");
        public static string TruckArrived(long pallets) =>
            T($"The sales truck arrived to load {pallets} pallet(s).",
                $"وصلت شاحنة البيع لتحميل {pallets} منصة.");
        public static string TruckSold(long pallets, long cans, long coins, long bonus) =>
            T($"Truck bought {pallets} pallet(s) ({cans} cans) for {coins} coins (+{bonus} bonus)!",
                $"اشترت الشاحنة {pallets} منصة ({cans} علبة) مقابل {coins} عملة (+{bonus} مكافأة)!");
        public static string MakeOperator => T("Make Operator", "اجعله مشغّلاً");
        public static string MakeCarrier => T("Make Carrier", "اجعله ناقلاً");
        public static string Switch => T("Switch", "بدّل");
        public static string OperatorEffect =>
            T("Stationed at a machine: +30% its speed",
                "يقف عند آلة: +30% سرعتها");
        public static string CarrierEffect =>
            T("Back to carrying cans from the piles",
                "يعود لنقل العلب من الأكوام");
        public static string WorkerMix(int operators, int carriers) =>
            T($"Op {operators} / Car {carriers}",
                $"مشغّل {operators} / ناقل {carriers}");
        public static string NowOperator(int operators) =>
            T($"Worker switched to operator ({operators} operator(s) now).",
                $"أصبح العامل مشغّلاً ({operators} مشغّل الآن).");
        public static string NowCarrier(int carriers) =>
            T($"Worker switched to carrier ({carriers} carrier(s) now).",
                $"أصبح العامل ناقلاً ({carriers} ناقل الآن).");
        public static string PrestigeName => T("Prestige", "إعادة الاستثمار");
        public static string PrestigeEffect(int level) =>
            T($"+10% earnings forever (now +{level * 10}%)",
                $"+10% أرباح للأبد (الآن +{level * 10}%)");
        public static string PrestigeProgress(long progress, long target) =>
            T($"{Num(progress)}/{Num(target)}", $"{Num(progress)}/{Num(target)}");
        public static string PrestigeButton => T("Prestige", "استثمر");
        public static string PrestigeTitle(int nextLevel) =>
            T($"Prestige to level {nextLevel}?",
                $"إعادة الاستثمار إلى المستوى {nextLevel}؟");
        public static string PrestigeBody(int nextLevel) =>
            T("Coins, upgrades, workers, zones and missions reset.\n" +
              "Your billion progress, statistics and daily quests stay.\n" +
              $"Permanent bonus becomes +{nextLevel * 10}% earnings, " +
              "and a star is added to the Billion Monument.",
              "تتصفر العملات والترقيات والعمال والمناطق والمهام.\n" +
              "يبقى تقدمك نحو المليار وإحصائياتك ومهامك اليومية.\n" +
              $"تصبح المكافأة الدائمة +{nextLevel * 10}% أرباح، " +
              "وتُضاف نجمة إلى نصب المليار.");
        public static string Confirm => T("Confirm", "تأكيد");
        public static string Cancel => T("Cancel", "إلغاء");
        public static string PrestigeDone(int level) =>
            T($"Prestige level {level}! Earnings permanently +{level * 10}%.",
                $"مستوى إعادة الاستثمار {level}! الأرباح +{level * 10}% للأبد.");
        public static string StatPrestige(int level) =>
            T($"Prestige: level {level} (+{level * 10}% earnings)",
                $"إعادة الاستثمار: مستوى {level} (+{level * 10}% أرباح)");
        public static string StatPallets(long pallets, long stored) =>
            T($"Pallets in storage: {pallets} ({stored} cans)",
                $"منصات في المخزون: {pallets} ({stored} علبة)");

        // ---------- Batch E: machine upgrades, contracts, North Yard ----------
        public static string MachinePanelTitle(string machineLogical, int level, int max) =>
            T($"{machineLogical} — Lv {level}/{max}",
              $"{machineLogical} — مستوى {level}/{max}");
        public static string MachinePanelBody(float speedNow, float cycleNow,
            int bufferNow, bool maxed, float speedNext, float cycleNext,
            int bufferNext) => maxed
            ? T($"Speed x{speedNow:F2}  •  {cycleNow:F1}s per batch\n" +
                $"Buffer: {bufferNow} slots in / out\n" +
                "Fully upgraded — this machine is at its best!",
                $"السرعة ×{speedNow:F2}  •  {cycleNow:F1} ث لكل دفعة\n" +
                $"المخزن: {bufferNow} خانة داخل / خارج\n" +
                "مطوّرة بالكامل — هذه الآلة في أفضل حال!")
            : T($"Speed x{speedNow:F2}  •  {cycleNow:F1}s per batch\n" +
                $"Buffer: {bufferNow} slots in / out\n" +
                $"Next level: speed x{speedNext:F2} ({cycleNext:F1}s), " +
                $"buffer {bufferNext} slots",
                $"السرعة ×{speedNow:F2}  •  {cycleNow:F1} ث لكل دفعة\n" +
                $"المخزن: {bufferNow} خانة داخل / خارج\n" +
                $"المستوى التالي: سرعة ×{speedNext:F2} ({cycleNext:F1} ث)، " +
                $"مخزن {bufferNext} خانة");
        public static string MachineUpgradeBuy(long cost) =>
            T($"Upgrade — {Num(cost)} coins", $"طوّر — {Num(cost)} عملة");
        public static string Close => T("Close", "إغلاق");
        public static string MachineUpgraded(string machineLogical, int level) =>
            T($"{machineLogical} upgraded to Lv {level}!",
              $"تمت ترقية {machineLogical} إلى المستوى {level}!");

        public static string ContractTitle => T("Company contract", "عقد شركة");
        public static string ContractOffer(string whatLogical, long target,
            long reward, int minutes) =>
            T($"Sell {target} {whatLogical} within {minutes} min\n" +
              $"Reward +{Num(reward)} coins",
              $"بِع {target} {whatLogical} خلال {minutes} دقيقة\n" +
              $"المكافأة +{Num(reward)} عملة");
        public static string ContractActive(string whatLogical, long progress,
            long target, int secondsLeft, long reward) =>
            T($"Sell {whatLogical}  {progress}/{target}\n" +
              $"Reward +{Num(reward)} coins   {secondsLeft / 60}:{secondsLeft % 60:D2} left",
              $"بِع {whatLogical}  {progress}/{target}\n" +
              $"المكافأة +{Num(reward)} عملة   بقي {secondsLeft / 60}:{secondsLeft % 60:D2}");
        /// <summary>Contract subject in LOGICAL order: a material, or
        /// packed/premium output when material is -1.</summary>
        public static string ContractWhat(int material) => material < 0
            ? (Arabic ? "علبة معبأة أو مميزة" : "packed/premium cans")
            : (Arabic ? "علبة " + MaterialName(material)
                      : MaterialName(material) + " cans");
        public static string ContractAccept => T("Accept", "اقبل");
        public static string ContractDecline => T("Decline", "ارفض");
        public static string ContractNew =>
            T("A company wants a contract — check the card!",
              "شركة تريد عقداً — انظر البطاقة!");
        public static string ContractAccepted =>
            T("Contract accepted. Good luck!", "تم قبول العقد. بالتوفيق!");
        public static string ContractDone(long reward) =>
            T($"Contract complete! +{Num(reward)} coins.",
              $"اكتمل العقد! +{Num(reward)} عملة.");
        public static string ContractExpired =>
            T("The contract expired — no penalty.",
              "انتهت مهلة العقد — دون أي عقوبة.");
        public static string ContractDeclined =>
            T("Contract declined.", "تم رفض العقد.");

        // ---------- Batch F: factory levels, achievements ----------
        /// <summary>HUD processed line with factory level suffix.</summary>
        public static string ProcessedWithLevel(string total, int level) =>
            T($"Processed: {total} / 1.0B  •  Factory Lv {level}",
              $"المعالجة: {total} / 1.0B  •  مستوى المصنع {level}");

        /// <summary>Factory perk name in LOGICAL order
        /// (0 sell, 1 worker, 2 machine, 3 bag).</summary>
        public static string PerkName(int kind) => kind switch
        {
            0 => Arabic ? "+2% سعر البيع" : "+2% sell price",
            1 => Arabic ? "+2% سرعة العمال" : "+2% worker speed",
            2 => Arabic ? "+2% سرعة الآلات" : "+2% machine speed",
            3 => Arabic ? "+1 خانة حقيبة" : "+1 bag slot",
            _ => string.Empty,
        };

        public static string FactoryLevelUp(int level, long reward, int perkKind) =>
            perkKind >= 0
                ? T($"Factory level {level}! +{Num(reward)} coins, perk: {PerkName(perkKind)}.",
                    $"مستوى المصنع {level}! +{Num(reward)} عملة، ميزة: {PerkName(perkKind)}.")
                : T($"Factory level {level} (max)! +{Num(reward)} coins.",
                    $"مستوى المصنع {level} (الأقصى)! +{Num(reward)} عملة.");

        public static string StatFactoryLevel(int level, long xp, long needed) =>
            T($"Factory level: {level}  (XP {Num(xp)}/{Num(needed)})",
              $"مستوى المصنع: {level}  (خبرة {Num(xp)}/{Num(needed)})");

        public static string StatFactoryPerks(int sellPct, int workerPct,
            int machinePct, int bagBonus) =>
            T($"Level perks: sell +{sellPct}%, workers +{workerPct}%, " +
              $"machines +{machinePct}%, bag +{bagBonus}",
              $"مزايا المستوى: بيع +{sellPct}%، عمال +{workerPct}%، " +
              $"آلات +{machinePct}%، حقيبة +{bagBonus}");

        public static string StatAchievements(int unlocked, int total,
            long coinsEarned) =>
            T($"Achievements: {unlocked}/{total}  (+{Num(coinsEarned)} coins earned)",
              $"الإنجازات: {unlocked}/{total}  (+{Num(coinsEarned)} عملة مكتسبة)");

        // ---------- Batch G: first-minute tutorial ----------
        public static string Skip => T("Skip", "تخطَّ");
        public static string ReplayTutorial =>
            T("Replay tutorial", "إعادة التعليم");
        public static string TutorialTitle =>
            T("Tutorial", "التعليم");
        /// <summary>Step counter prefix; text is already display-shaped
        /// by the Tutorial* strings, so no second shaping pass here.</summary>
        public static string TutorialStep(int step, int total, string text) =>
            $"({step}/{total})  {text}";
        public static string TutorialMove =>
            T("Welcome! Drag the left stick to walk around.",
              "أهلاً بك! حرّك العصا اليسرى للمشي.");
        public static string TutorialCollect =>
            T("Follow the arrow to the can heap and tap USE to collect cans.",
              "اتبع السهم إلى كومة العلب واضغط «استخدام» لجمع العلب.");
        public static string TutorialSell =>
            T("Take your cans to the green SELL kiosk and sell them.",
              "خذ علبك إلى كشك البيع الأخضر وبِعها.");
        public static string TutorialFeedCollect =>
            T("Collect a few more cans from the heap for the factory line.",
              "اجمع بعض العلب الإضافية من الكومة لخط المصنع.");
        public static string TutorialFeed =>
            T("Feed the cans into the Sorter — the line sorts, washes, " +
              "dries, crushes, recycles and packs them.",
              "أدخل العلب في الفرازة — الخط يفرز ويغسل ويجفف ويسحق " +
              "ويدوّر ويعبّئ.");
        public static string TutorialShopEarn(long needed) =>
            T($"Earn {needed} coins by selling or feeding cans, then open " +
              "the Shop (top right).",
              $"اربح {needed} عملة بالبيع أو تغذية الخط، ثم افتح المتجر " +
              "(أعلى اليمين).");
        public static string TutorialShop =>
            T("Open the Shop (top right) and buy your first upgrade.",
              "افتح المتجر (أعلى اليمين) واشترِ أول ترقية.");
        public static string TutorialDone =>
            T("Tutorial complete — collect, sell, feed the line, upgrade. " +
              "One billion cans await!",
              "اكتمل التعليم — اجمع وبِع وغذِّ الخط وطوّر. " +
              "مليار علبة بانتظارك!");

        // ---------- Toasts ----------
        public static string Bought(string localizedName, int level) =>
            T($"Bought {localizedName} Lv {level}.", $"تم شراء {localizedName} — مستوى {level}.");
        /// <summary>Daily reward toast (round 3).</summary>
        public static string DailyReward(long coins, int streak) =>
            T($"Daily reward: +{coins} coins (day {streak})!",
                $"مكافأة يومية: +{coins} عملة (اليوم {streak})!");

        /// <summary>Achievement toast (round 3); name in logical order.</summary>
        public static string Achievement(string localizedName, long reward) =>
            T($"Achievement: {localizedName}! +{reward} coins.",
                $"إنجاز: {localizedName}! +{reward} عملة.");

        public static string AchievementName(string id) => id switch
        {
            "ach_process_100" => Arabic ? "عالج 100 علبة" : "Process 100 cans",
            "ach_process_1000" => Arabic ? "عالج 1000 علبة" : "Process 1000 cans",
            "ach_process_10000" => Arabic ? "عالج 10000 علبة" : "Process 10000 cans",
            "ach_worker_1" => Arabic ? "أول عامل" : "First worker",
            "ach_worker_5" => Arabic ? "طاقم كامل من 5 عمال" : "Full crew of 5",
            "ach_all_yards" => Arabic ? "افتح كل الساحات" : "Open every yard",
            "ach_rich" => Arabic ? "اجمع 5000 عملة" : "Hold 5000 coins",
            // Batch F additions (coin rewards paid once on unlock).
            "ach_process_100000" => Arabic ? "عالج 100000 علبة" : "Process 100,000 cans",
            "ach_process_1000000" => Arabic ? "عالج مليون علبة" : "Process 1,000,000 cans",
            "ach_rich_25000" => Arabic ? "اجمع 25000 عملة" : "Hold 25,000 coins",
            "ach_prestige_1" => Arabic ? "أول إعادة استثمار" : "First prestige",
            "ach_machine_max" => Arabic ? "طوّر آلة للمستوى الأقصى" : "Max out a machine",
            "ach_factory_10" => Arabic ? "مستوى مصنع 10" : "Factory level 10",
            "ach_factory_25" => Arabic ? "مستوى مصنع 25" : "Factory level 25",
            _ => id,
        };

        /// <summary>Offline earnings toast (round 2).</summary>
        public static string OfflineEarnings(long coins) =>
            T($"Your workers earned {coins} coins while you were away!",
                $"ربح عمالك {coins} عملة أثناء غيابك!");

        public static string MissionComplete(string localizedName, long reward) =>
            T($"Mission complete: {localizedName}! +{reward} coins.",
                $"اكتملت المهمة: {localizedName}! +{reward} عملة.");

        /// <summary>Translate a toast raised in English; unknown text passes through.</summary>
        public static string Toast(string english)
        {
            if (string.IsNullOrEmpty(english) || !Arabic) return english;

            // Parameterized toasts (build #14 video: these two reached
            // the phone in English inside the Arabic UI).
            Match m;
            if ((m = Regex.Match(english,
                    @"^Rejected (\d+) can\(s\) — wrong type for this machine\.$")).Success)
                return ArabicText.Display(
                    $"تم رفض {m.Groups[1].Value} علبة — نوع غير مناسب لهذه الآلة.", true);
            if ((m = Regex.Match(english,
                    @"^(\d+) can\(s\) stayed in your bag — they need sorting first\.$")).Success)
                return ArabicText.Display(
                    $"بقيت {m.Groups[1].Value} علبة في حقيبتك — تحتاج إلى فرز أولاً.", true);
            if ((m = Regex.Match(english,
                    @"^Fed (\d+) can\(s\) into the sorter\.$")).Success)
                return ArabicText.Display(
                    $"تم إدخال {m.Groups[1].Value} علبة في الفرازة.", true);
            if ((m = Regex.Match(english,
                    @"^Sold (\d+) packed cans for (\d+) coins\.$")).Success)
                return ArabicText.Display(
                    $"بعت {m.Groups[1].Value} علبة معبأة مقابل {m.Groups[2].Value} عملة.", true);
            if ((m = Regex.Match(english,
                    @"^Sold (\d+) cans for (\d+) coins\.$")).Success)
                return ArabicText.Display(
                    $"بعت {m.Groups[1].Value} علبة مقابل {m.Groups[2].Value} عملة.", true);
            if ((m = Regex.Match(english,
                    @"^(South|East|West|North) Yard needs (.+)\.$")).Success)
            {
                string zone = m.Groups[1].Value switch
                {
                    "East" => "الساحة الشرقية",
                    "West" => "الساحة الغربية",
                    "North" => "الساحة الشمالية",
                    _ => "الساحة الجنوبية",
                };
                string need = m.Groups[2].Value
                    .Replace("more processed cans", "علبة معالجة إضافية")
                    .Replace("more coins", "عملة إضافية")
                    .Replace(" and ", " و");
                return ArabicText.Display($"{zone} تحتاج إلى {need}.", true);
            }
            // Machine status line: "Sorter: Working 40% • In 3 • Out 1"
            if ((m = Regex.Match(english,
                    @"^(.+): (\w+) (\d+%) • In (\d+) • Out (\d+)$")).Success)
            {
                string status = m.Groups[2].Value switch
                {
                    "Working" => "تعمل",
                    "Idle" => "خاملة",
                    "Blocked" => "محظورة",
                    "Broken" => "معطلة",
                    "NoPower" => "بلا طاقة",
                    "Disabled" => "متوقفة",
                    _ => m.Groups[2].Value,
                };
                return ArabicText.Display(
                    $"{MachineName(m.Groups[1].Value)}: {status} {m.Groups[3].Value} • " +
                    $"الداخل {m.Groups[4].Value} • الخارج {m.Groups[5].Value}", true);
            }

            return english switch
            {
                "Bag is full — sell your cans first." => ArabicText.Display("الحقيبة ممتلئة — بِع علبك أولاً.", true),
                "The pile is empty." => ArabicText.Display("الكومة فارغة.", true),
                "Save loaded." => ArabicText.Display("تم تحميل الحفظ.", true),
                "Save file could not be loaded — starting fresh." => ArabicText.Display("تعذّر تحميل الحفظ — بداية جديدة.", true),
                "No save file yet." => ArabicText.Display("لا يوجد حفظ بعد.", true),
                "Not enough coins." => ArabicText.Display("لا تملك عملات كافية.", true),
                "South Yard unlocked! A richer pile awaits." => ArabicText.Display("تم فتح الساحة الجنوبية! كومة أغنى بانتظارك.", true),
                "East Yard unlocked! A richer pile awaits." => ArabicText.Display("تم فتح الساحة الشرقية! كومة أغنى بانتظارك.", true),
                "West Yard unlocked! A richer pile awaits." => ArabicText.Display("تم فتح الساحة الغربية! كومة أغنى بانتظارك.", true),
                "North Yard unlocked! A richer pile awaits." => ArabicText.Display("تم فتح الساحة الشمالية! كومة أغنى بانتظارك.", true),
                "Sorter input is full." => ArabicText.Display("مدخل الفرازة ممتلئ.", true),
                "No packed cans yet — the line is still working." => ArabicText.Display("لا علب معبأة بعد — الخط ما زال يعمل.", true),
                "Nothing sellable in your bag." => ArabicText.Display("لا شيء قابل للبيع في حقيبتك.", true),
                "You did it — 1,000,000,000 cans processed!" => ArabicText.Display("أحسنت — تمت معالجة 1,000,000,000 علبة!", true),
                "Quality reduced to keep the game smooth." => ArabicText.Display("تم تخفيض الجودة للحفاظ على سلاسة اللعبة.", true),
                "Battery low — quality reduced." => ArabicText.Display("البطارية منخفضة — تم تخفيض الجودة.", true),
                _ => english,
            };
        }
    }
}
