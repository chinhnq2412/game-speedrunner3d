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

        /// <summary>The pause panel.</summary>
        public const string Paused = "pause.title", Resume = "pause.resume", SettingsButton = "pause.settings",
            GiveUp = "pause.giveup", GiveUpNote = "pause.note";

        /// <summary>The settings panel.</summary>
        public const string Settings = "settings.title", LanguageRow = "settings.language", CrewRow = "settings.crew",
            CalmCamera = "settings.camera", CalmCameraNote = "settings.camera.note", LessMotion = "settings.motion",
            LessMotionNote = "settings.motion.note", AssistNote = "settings.note", On = "settings.on", Off = "settings.off";

        /// <summary>The panel of a sneaker stand.</summary>
        public const string GearStep = "gear.step", GearStepOne = "gear.step.one", GearNow = "gear.now", GearGet = "gear.get",
            GearLeft = "gear.left", GearMore = "gear.more", GearMoreOne = "gear.more.one", GearWearing = "gear.wearing";

        /// <summary>What a stand and the result panel say when this version sells no further pair.</summary>
        public const string GearLater = "gear.later";

        /// <summary>The hint in words: ready, risky, too fast.</summary>
        public static readonly string[] Hint = { "hint.0", "hint.1", "hint.2" };

        /// <summary>Name of a zone; index 0 is zone 1.</summary>
        public static readonly string[] ZoneName = { "zone.1.name", "zone.2.name", "zone.3.name" };

        /// <summary>What to look out for in a zone; index 0 is zone 1.</summary>
        public static readonly string[] ZoneDanger = { "zone.1.danger", "zone.2.danger", "zone.3.danger" };

        /// <summary>Title of the panel after a knock-out, by HitCause.</summary>
        public static readonly string[] FailTitle = { "result.fail.0", "result.fail.1", "result.fail.2" };

        /// <summary>Tip after a knock-out, by HitCause.</summary>
        public static readonly string[] FailTip = { "result.tip.0", "result.tip.1", "result.tip.2" };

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
    }
}
