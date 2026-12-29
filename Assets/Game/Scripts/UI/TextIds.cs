namespace SpeedRunner.UI
{
    /// <summary>
    /// Ids of all texts in Data/Text/text.json. Code names a text only through this class; a test compares the class with the
    /// file, so no id can be missing and no text can be left over.
    /// </summary>
    public static class TextIds
    {
        /// <summary>The words "AI" on a chip, and "AI · Relay Crew" on a name plate. Neither shows while the crew has no tags.</summary>
        public const string AiChip = "ai.chip", AiLine = "ai.line";

        /// <summary>The note of the settings that the game plays offline.</summary>
        public const string OfflineNote = "settings.offline";

        /// <summary>Words of the HUD: level, km/h, the next zone, the spark count.</summary>
        public const string Level = "hud.level", Speed = "hud.kmh", Next = "hud.next", SparkCount = "hud.sparks";

        /// <summary>The multiplier of the sparks.</summary>
        public const string Multiplier = "hud.multiplier";

        /// <summary>How far a danger behind Tavi is away.</summary>
        public const string Metres = "hud.metres";

        /// <summary>A beacon of zone 9 has lit up: its number and how many there are.</summary>
        public const string BeaconLit = "beacon.lit";

        /// <summary>Words on the round buttons.</summary>
        public const string Jump = "button.jump", Spin = "button.spin", Stop = "button.stop";

        /// <summary>Why the Spin Ring is locked.</summary>
        public const string RingNote = "ring.note";

        /// <summary>What a player is told when the game cannot be saved: it is tried again; nothing of this session is kept.</summary>
        public static readonly string[] SaveNotice = { "save.retry", "save.off" };

        /// <summary>Labels in the world and on the split plate.</summary>
        public const string StartGate = "world.start", Bank = "world.bank", GoFor = "world.go";

        /// <summary>Both halves of the speed line at a gate.</summary>
        public const string SignYou = "sign.you", SignNeed = "sign.need";

        /// <summary>The speed from which a zone is fair, behind its hint in the plate at the top.</summary>
        public const string HintSpeed = "hint.speed";

        /// <summary>The sign on the closed fence at the end of this version. Gameplay writes it on the fence.</summary>
        public const string FenceClosed = "fence.closed";

        /// <summary>Titles and rows of the panel after a bank.</summary>
        public const string Banked = "result.banked", Medals = "result.medals", MedalOne = "result.medal.one",
            MedalTotal = "result.total", NextPair = "result.pair.more", NextPairReady = "result.pair.ready";

        /// <summary>Why the prize at the closed fence is the one of the zone before.</summary>
        public const string WayEnds = "result.end";

        /// <summary>Buttons of the result panels.</summary>
        public const string RunAgain = "result.again", ToHall = "result.hall", TryAgain = "result.retry", TrainMore = "result.train";

        /// <summary>The line of the panel after a knock-out that says what is not lost.</summary>
        public const string KeepSparks = "result.keep";

        /// <summary>Rows about the crew.</summary>
        public const string RanWith = "result.ran", FirstCrew = "result.first.crew", FirstYou = "result.first.you";

        /// <summary>
        /// The finish: its title, the words over its three numbers, its buttons, and the one that ends the credits. CREDITS also heads the names.
        /// </summary>
        public const string FinishTitle = "finish.title", FinishTime = "finish.time", FinishLevel = "finish.level", FinishMedals = "finish.medals",
            FinishCredits = "finish.credits", FinishOverdrive = "finish.overdrive", FinishSkip = "finish.skip";

        /// <summary>The credits: the font, its licence, and the last line. Their order, and the names of the makers, are in CreditLines.</summary>
        public const string CreditsFont = "credits.font", CreditsLicence = "credits.licence", CreditsThanks = "credits.thanks";

        /// <summary>The pause panel.</summary>
        public const string Paused = "pause.title", Resume = "pause.resume", SettingsButton = "pause.settings",
            GiveUp = "pause.giveup", GiveUpNote = "pause.note";

        /// <summary>The settings panel.</summary>
        public const string Settings = "settings.title", LanguageRow = "settings.language", CrewRow = "settings.crew",
            CalmCamera = "settings.camera", CalmCameraNote = "settings.camera.note", LessMotion = "settings.motion",
            LessMotionNote = "settings.motion.note", AssistNote = "settings.note", On = "settings.on", Off = "settings.off";

        /// <summary>Rows of the tab Game, and what they say when they cannot be used.</summary>
        public const string MusicRow = "settings.music", SoundRow = "settings.sound", VibrationRow = "settings.vibration",
            NoVibration = "settings.vibration.none", TextSizeRow = "settings.textsize", ButtonSizeRow = "settings.buttonsize",
            JumpSideRow = "settings.jumpside", CameraSpeedRow = "settings.speed", Percent = "settings.percent", TipsRow = "settings.tips",
            TipsButton = "settings.tips.show", ResetRow = "settings.reset", ResetButton = "settings.reset.button",
            ResetAtHome = "settings.reset.home";

        /// <summary>The switch of a play test. It shows only in a build that is made for one.</summary>
        public const string PlayTestRow = "settings.playtest";

        /// <summary>A row of the tab World.</summary>
        public const string SoftSnowRow = "settings.snow";

        /// <summary>Rows of the tab Assist, each with the line that says what it does.</summary>
        public const string AutoRun = "settings.autorun", AutoRunNote = "settings.autorun.note", SafetyBar = "settings.safety",
            SafetyBarNote = "settings.safety.note", CalmDangers = "settings.calm", CalmDangersNote = "settings.calm.note",
            ClearDangers = "settings.clear", ClearDangersNote = "settings.clear.note", SoundCaptions = "settings.captions",
            SoundCaptionsNote = "settings.captions.note";

        /// <summary>Both questions before the progress is erased, and what is said after it.</summary>
        public const string ResetFirst = "reset.first", ResetLoss = "reset.first.loss", ResetStays = "reset.first.stays",
            ResetFirstYes = "reset.first.yes", ResetFirstNo = "reset.first.no", ResetSecond = "reset.second", ResetFinal = "reset.second.final",
            ResetSecondNo = "reset.second.no", ResetSecondYes = "reset.second.yes", ResetDone = "reset.done";

        /// <summary>Names of the tabs of the settings, from left to right.</summary>
        public static readonly string[] SettingsTab = { "settings.tab.0", "settings.tab.1", "settings.tab.2" };

        /// <summary>Names of the text sizes; the first two are the button sizes as well.</summary>
        public static readonly string[] SizeName = { "size.0", "size.1", "size.2" };

        /// <summary>Sides of the jump button by their number in ProgressData.jumpSide.</summary>
        public static readonly string[] SideName = { "side.0", "side.1" };

        /// <summary>The panel of a sneaker stand.</summary>
        public const string GearStep = "gear.step", GearStepOne = "gear.step.one", GearNow = "gear.now", GearGet = "gear.get",
            GearLeft = "gear.left", GearMore = "gear.more", GearMoreOne = "gear.more.one", GearWearing = "gear.wearing";

        /// <summary>What a stand and the result panel say when there is no further pair.</summary>
        public const string GearAll = "gear.all";

        /// <summary>The title screen: the two lines of the title, its button, the lit zones, level and speed, and the question before it leaves.</summary>
        public const string TitleFirst = "home.title.first", TitleSecond = "home.title.second", Run = "home.run", ZonesLit = "home.lit",
            Progress = "home.progress", LeaveAgain = "home.leave";

        /// <summary>HOME in the pause panel of the hall.</summary>
        public const string ToHome = "pause.home";

        /// <summary>The menu buttons, which are also the titles of their screens, and the level that opens the locked one.</summary>
        public const string Map = "menu.map", Sneakers = "menu.sneakers", Trails = "menu.trails", FromLevel = "menu.level";

        /// <summary>The big button of the shop and the line over it.</summary>
        public const string ShopUse = "shop.use", ShopUsing = "shop.using", ShopOwned = "shop.owned", ShopLocked = "shop.locked",
            ShopBestPair = "shop.best", ShopNow = "shop.now", ShopPairFirst = "shop.pair.first", ShopTrailFirst = "shop.trail.first";

        /// <summary>The lowest line of a card in the shop.</summary>
        public const string CardWearing = "card.wearing", CardUsing = "card.using", CardOwned = "card.owned", CardMore = "card.more",
            CardPairFirst = "card.pair.first", CardTrailFirst = "card.trail.first";

        /// <summary>What a trail does.</summary>
        public const string TrailSparks = "trail.sparks";

        /// <summary>The map: its start button, the line over it, and the two places that are no zone.</summary>
        public const string StartHere = "map.start", StartFree = "map.free", StartUses = "map.uses", StartUsesOne = "map.uses.one",
            ReachFirst = "map.reach", HallName = "map.hall", CrownName = "map.crown";

        /// <summary>
        /// The Overdrive panel: its title, which is also the name of its button, the trade in two lines, what stays, both steps of the
        /// answer, how far the level is, and that every tier has been taken.
        /// </summary>
        public const string Overdrive = "overdrive.title", OverdriveLevel = "overdrive.level", OverdriveFactor = "overdrive.factor",
            OverdriveKeep = "overdrive.keep", OverdriveLater = "overdrive.later", OverdriveGo = "overdrive.go",
            OverdriveSure = "overdrive.sure", OverdriveProgress = "overdrive.progress", OverdriveAll = "overdrive.all";

        /// <summary>The line that says once for each tier that Overdrive can be taken.</summary>
        public const string OverdriveReady = "overdrive.ready";

        /// <summary>The coach marks: run, the same with Auto-run, what steps do, train, jump, bank, look around. There is no mark 6.</summary>
        public const string TipRun = "tip.run", TipSteer = "tip.steer", TipSteps = "tip.steps", TipSpin = "tip.spin", TipJump = "tip.jump",
            TipBank = "tip.bank", TipLook = "tip.look";

        /// <summary>The hint in words: ready, risky, too fast.</summary>
        public static readonly string[] Hint = { "hint.0", "hint.1", "hint.2" };

        /// <summary>Name of a zone; index 0 is zone 1.</summary>
        public static readonly string[] ZoneName =
        {
            "zone.1.name", "zone.2.name", "zone.3.name", "zone.4.name", "zone.5.name", "zone.6.name", "zone.7.name", "zone.8.name", "zone.9.name"
        };

        /// <summary>What to look out for in a zone; index 0 is zone 1.</summary>
        public static readonly string[] ZoneDanger =
        {
            "zone.1.danger", "zone.2.danger", "zone.3.danger", "zone.4.danger", "zone.5.danger", "zone.6.danger", "zone.7.danger",
            "zone.8.danger", "zone.9.danger"
        };

        /// <summary>Title of the panel after a knock-out, by HitCause.</summary>
        public static readonly string[] FailTitle =
        {
            "result.fail.0", "result.fail.1", "result.fail.2", "result.fail.3", "result.fail.4", "result.fail.5", "result.fail.6", "result.fail.7", "result.fail.8"
        };

        /// <summary>Tip after a knock-out, by HitCause.</summary>
        public static readonly string[] FailTip =
        {
            "result.tip.0", "result.tip.1", "result.tip.2", "result.tip.3", "result.tip.4", "result.tip.5", "result.tip.6", "result.tip.7", "result.tip.8"
        };

        /// <summary>Tip after a fall, by zone from 1: the open edges of the later zones ask for something else than the wind does.</summary>
        public static readonly string[] FallTip =
        {
            "result.tip.3", "result.tip.3", "result.tip.3", "result.tip.3", "result.tip.3", "result.tip.3", "result.fall.7", "result.fall.8", "result.fall.9"
        };

        /// <summary>Names of the languages in the order of TextTable.Languages. Each is written in its own language.</summary>
        public static readonly string[] LanguageName = { "language.0", "language.1" };

        /// <summary>Crew sizes by their number in ProgressData.crew: off, a few, full.</summary>
        public static readonly string[] CrewSize = { "crew.size.0", "crew.size.1", "crew.size.2" };

        /// <summary>Names of the co-players by their number in the roster.</summary>
        public static readonly string[] CrewName =
        {
            "crew.0", "crew.1", "crew.2", "crew.3", "crew.4", "crew.5", "crew.6", "crew.7"
        };

        /// <summary>Names of the sneakers; index 0 is the pair Tavi starts with.</summary>
        public static readonly string[] PairName =
        {
            "pair.1", "pair.2", "pair.3", "pair.4", "pair.5", "pair.6", "pair.7", "pair.8"
        };

        /// <summary>Names of the trails by their number; 0 is running without one.</summary>
        public static readonly string[] TrailName =
        {
            "trail.0", "trail.1", "trail.2", "trail.3", "trail.4", "trail.5", "trail.6"
        };
    }
}
