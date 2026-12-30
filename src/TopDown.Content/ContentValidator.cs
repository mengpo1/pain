using System.Numerics;
using TopDown.Core.Definitions;

namespace TopDown.Content;

/// <summary>
/// Checks references between definitions after loading, so content mistakes are reported
/// clearly at startup instead of failing in the middle of a game.
/// </summary>
internal static class ContentValidator
{
    /// <summary>Experimental floor rules (ACTION-03): values that would stall or break a struggle, unknown names.</summary>
    private static void ValidateGround(TopDown.Core.Ground.GroundSettings ground, DefinitionSet defs, DiagnosticList d, string source, IEnumerable<string> levels)
    {
        if (ground.Presses.MaxPerSecond < 0f) d.Error(source, "'presses.maxPerSecond' must be 0 (no limit) or more.");
        if (ground.Presses.SwallowAfter < 0f) d.Error(source, "'presses.swallowAfter' must be 0 or more.");
        if (ground.GetUp.Presses <= 0f) d.Error(source, "'getUp.presses' must be > 0.");
        if (ground.GetUp.Delay < 0f) d.Error(source, "'getUp.delay' must be 0 or more.");
        if (ground.Struggle.AttackerStep <= 0f || ground.Struggle.DefenderStep <= 0f)
            d.Error(source, "'struggle.attackerStep' and 'struggle.defenderStep' must be > 0.");
        // ACTION-04/E3b R4.
        if (ground.Struggle.SinglePress is null) { ground.Struggle.SinglePress = new(); d.Error(source, "'struggle.singlePress' must be a list."); }
        if (ground.Struggle.SinglePressAnatomies is null) { ground.Struggle.SinglePressAnatomies = new(); d.Error(source, "'struggle.singlePressAnatomies' must be a list."); }
        foreach (string level in ground.Struggle.SinglePress.Where(l => !TopDown.Core.Difficulty.DifficultyKeys.Levels.Contains(l)))
            d.Error(source, $"'struggle.singlePress': unknown level '{level}'. Known: {string.Join(", ", TopDown.Core.Difficulty.DifficultyKeys.Levels)}.");
        foreach (string anatomy in ground.Struggle.SinglePressAnatomies.Where(a => !defs.Actors.Values.Any(c => c.Anatomy == a)))
            d.Warning(source, $"'struggle.singlePressAnatomies': no character has the anatomy '{anatomy}'.");
        if (ground.Fatigue.Floor is < 0f or > 1f) d.Error(source, "'fatigue.floor' must be between 0 and 1.");
        if (ground.Fatigue.PerPress < 0f || ground.Fatigue.Recovery < 0f || ground.Fatigue.RestDelay < 0f)
            d.Error(source, "'fatigue' values must be 0 or more.");
        if (ground.Ai.Jitter is < 0f or > 0.9f) d.Error(source, "'ai.jitter' must be between 0 and 0.9.");
        if (ground.Ai.LetGoBelowEndurance is < 0f or > 1f) d.Error(source, "'ai.letGoBelowEndurance' must be between 0 and 1.");

        string[] methods = Enum.GetNames<TopDown.Core.World.HitMethod>().Select(n => n.ToLowerInvariant()).ToArray();
        foreach ((string key, var cause) in ground.Causes)
        {
            string method = key.Split(':')[0];
            if (key is not (TopDown.Core.Ground.GroundSettings.DefaultKey or TopDown.Core.Ground.GroundSettings.ReleaseCause) && !methods.Contains(method))
                d.Error(source, $"'causes.{key}': unknown cause. Use a method ({string.Join(", ", methods)}), 'method:damageType', 'release' or 'default'.");
            if (cause.Seconds is < 0f || cause.Scale < 0f) d.Error(source, $"'causes.{key}': 'seconds' and 'scale' must be 0 or more.");
            if (cause.Effort <= 0f) d.Error(source, $"'causes.{key}.effort' must be > 0.");
            if (cause.MinForceRatio < 0f) d.Error(source, $"'causes.{key}.minForceRatio' must be 0 or more.");
        }

        foreach ((string name, var position) in ground.Positions)
        {
            if (position.Start is <= 0f or >= 1f) d.Error(source, $"'positions.{name}.start' must be between 0 and 1, both excluded.");
            if (position.Attacker <= 0f || position.Defender <= 0f) d.Error(source, $"'positions.{name}': 'attacker' and 'defender' must be > 0.");
            if (position.PushSpeed < 0f || position.Stagger < 0f) d.Error(source, $"'positions.{name}': 'pushSpeed' and 'stagger' must be 0 or more.");
        }

        foreach ((string animation, string position) in ground.AnimationPositions)
        {
            if (!Enum.TryParse(animation, ignoreCase: true, out ExecutionAnimation _))
                d.Error(source, $"'animationPositions.{animation}': unknown execution animation.");
            if (!ground.Positions.ContainsKey(position))
                d.Error(source, $"'animationPositions.{animation}': no position '{position}' in 'positions'.");
        }

        if (ground.Struggle.Prefer.Length > 0 && !ground.Positions.ContainsKey(ground.Struggle.Prefer))
            d.Error(source, $"'struggle.prefer': no position '{ground.Struggle.Prefer}' in 'positions'.");
        foreach ((string weapon, float force) in ground.WeaponForce)
        {
            if (force <= 0f) d.Error(source, $"'weaponForce.{weapon}' must be > 0.");
            if (weapon != TopDown.Core.Ground.GroundSettings.DefaultKey && !defs.Weapons.ContainsKey(weapon))
                d.Warning(source, $"'weaponForce.{weapon}': no such weapon.");
        }

        if (ground.GetUp.PressesAfterEscape < 0f) d.Error(source, "'getUp.pressesAfterEscape' must be 0 (as any fall) or more.");
        var counters = ground.Counters;
        foreach ((string position, List<string> order) in counters.ByPosition)
        {
            if (position != TopDown.Core.Ground.GroundSettings.DefaultKey && !ground.Positions.ContainsKey(position))
                d.Error(source, $"'counters.byPosition.{position}': no position '{position}' in 'positions'.");
            foreach (string kind in order.Where(k => !TopDown.Core.Ground.CounterSettings.Known.Contains(k)))
                d.Error(source, $"'counters.byPosition.{position}': unknown counter '{kind}'. Known: {string.Join(", ", TopDown.Core.Ground.CounterSettings.Known)}.");
        }

        if (counters.Kneel.Seconds < 0f || counters.Projection.Seconds < 0f || counters.Second.Seconds < 0f)
            d.Error(source, "'counters': seconds must be 0 or more.");
        if (counters.Kneel.PushSpeed < 0f || counters.Projection.Speed < 0f || counters.Projection.Room < 0f || counters.Second.PushSpeed < 0f)
            d.Error(source, "'counters': speeds and room must be 0 or more.");
        if (counters.Leg.Chance is < 0f or > 1f) d.Error(source, "'counters.leg.chance' must be between 0 and 1.");
        foreach (string position in counters.Leg.Positions.Where(p => counters.Enabled && !ground.Positions.ContainsKey(p)))
            d.Error(source, $"'counters.leg.positions': no position '{position}' in 'positions'.");

        var duo = ground.Duo;
        if (duo.CollectiveBonus is < -0.5f or > 1f) d.Error(source, "'duo.collectiveBonus' must be between -0.5 and 1.");
        if (duo.Start is <= 0f or >= 1f) d.Error(source, "'duo.start' must be between 0 and 1, both excluded.");
        if (duo.JoinCap is < 0f or >= 1f) d.Error(source, "'duo.joinCap' must be between 0 (included) and 1 (excluded).");
        if (duo.Defender <= 0f) d.Error(source, "'duo.defender' must be > 0.");
        if (duo.JoinRange < 0f || duo.Leash <= 0f) d.Error(source, "'duo.joinRange' must be 0 or more and 'duo.leash' > 0.");
        foreach ((string position, List<string> order) in duo.Configurations)
        {
            if (position != TopDown.Core.Ground.GroundSettings.DefaultKey && !ground.Positions.ContainsKey(position))
                d.Error(source, $"'duo.configurations.{position}': no position '{position}' in 'positions'.");
            foreach (string name in order.Where(n => !TopDown.Core.Ground.DuoSettings.Known.Contains(n)))
                d.Error(source, $"'duo.configurations.{position}': unknown configuration '{name}'. Known: {string.Join(", ", TopDown.Core.Ground.DuoSettings.Known)}.");
        }

        if (duo.Prefer.Length > 0 && !TopDown.Core.Ground.DuoSettings.Known.Contains(duo.Prefer))
            d.Error(source, $"'duo.prefer': unknown configuration '{duo.Prefer}'.");
        foreach ((string level, string position) in ground.Struggle.PreferByLevel)
        {
            if (!ground.Positions.ContainsKey(position)) d.Error(source, $"'struggle.preferByLevel.{level}': no position '{position}' in 'positions'.");
            if (!levels.Contains(level)) d.Warning(source, $"'struggle.preferByLevel.{level}': no such level.");
        }

        foreach ((string level, string configuration) in duo.PreferByLevel)
        {
            if (!TopDown.Core.Ground.DuoSettings.Known.Contains(configuration)) d.Error(source, $"'duo.preferByLevel.{level}': unknown configuration '{configuration}'.");
            if (!levels.Contains(level)) d.Warning(source, $"'duo.preferByLevel.{level}': no such level.");
        }
        // ACTION-03/E2: allowed configurations, reversal, feedback cues, recovery phase.
        foreach (string name in duo.Allowed.Where(n => !TopDown.Core.Ground.DuoSettings.Known.Contains(n)))
            d.Error(source, $"'duo.allowed': unknown configuration '{name}'. Known: {string.Join(", ", TopDown.Core.Ground.DuoSettings.Known)}.");
        if (duo.Enabled && duo.Allowed.Count == 0) d.Warning(source, "'duo.allowed' is empty: no pair can form (use 'duo.enabled': false).");
        if (counters.Kneel.RecoverSeconds < 0f || counters.Kneel.RecoverSeconds > counters.Kneel.Seconds)
            d.Error(source, "'counters.kneel.recoverSeconds' must be between 0 and 'counters.kneel.seconds'.");
        var reversal = counters.Reversal;
        string modes = string.Join(", ", TopDown.Core.Ground.ReversalSettings.Modes);
        if (!TopDown.Core.Ground.ReversalSettings.Modes.Contains(reversal.Mode)) d.Error(source, $"'counters.reversal.mode': unknown mode '{reversal.Mode}'. Known: {modes}.");
        foreach ((string level, string mode) in reversal.ModeByLevel)
        {
            if (!TopDown.Core.Ground.ReversalSettings.Modes.Contains(mode)) d.Error(source, $"'counters.reversal.modeByLevel.{level}': unknown mode '{mode}'. Known: {modes}.");
            if (!levels.Contains(level)) d.Warning(source, $"'counters.reversal.modeByLevel.{level}': no such level.");
        }

        bool reversals = reversal.Mode != TopDown.Core.Ground.ReversalSettings.Off || reversal.ModeByLevel.Count > 0;
        foreach (string position in reversal.Positions.Where(p => reversals && !ground.Positions.ContainsKey(p)))
            d.Error(source, $"'counters.reversal.positions': no position '{position}' in 'positions'.");
        if (reversal.Start is < 0f or >= 1f) d.Error(source, "'counters.reversal.start' must be 0 (the position's start) or between 0 and 1, 1 excluded.");
        if (reversal.AiChance is < 0f or > 1f) d.Error(source, "'counters.reversal.aiChance' must be between 0 and 1.");
        if (reversal.MaxChain < 0 || reversal.ChainWindow < 0f || reversal.ThirdPartyRange < 0f || reversal.LetGoGuard < 0f || reversal.Room < 0f)
            d.Error(source, "'counters.reversal': 'maxChain', 'chainWindow', 'thirdPartyRange', 'letGoGuard' and 'room' must be 0 or more.");
        foreach ((string cue, var feedback) in ground.Feedback)
        {
            if (!KnownFeedbackCues.Contains(cue)) d.Error(source, $"'feedback.{cue}': unknown cue. Known: {string.Join(", ", KnownFeedbackCues)}.");
            if (feedback.MinInterval < 0f || feedback.Volume is < 0f or > 1f) d.Error(source, $"'feedback.{cue}': 'minInterval' must be 0 or more and 'volume' between 0 and 1.");
            if (feedback.Impact.Concat(feedback.Voice).Concat(feedback.Recover).Any(string.IsNullOrWhiteSpace)) d.Error(source, $"'feedback.{cue}': empty sound id.");
        }

        foreach ((string role, List<string> keys) in ground.Animations)
        {
            if (!KnownPoseRoles.Contains(role)) d.Error(source, $"'animations.{role}': unknown role. Known: {string.Join(", ", KnownPoseRoles)}.");
            if (keys.Count == 0 || keys.Any(string.IsNullOrWhiteSpace)) d.Error(source, $"'animations.{role}': give at least one pose key, none empty.");
        }

        foreach ((string actor, var values) in ground.Actors)
        {
            if (actor != TopDown.Core.Ground.GroundSettings.DefaultKey && !defs.Actors.ContainsKey(actor))
                d.Warning(source, $"'actors.{actor}': no such character.");
            if (values.Strength is <= 0f || values.Resistance is <= 0f || values.Endurance is <= 0f)
                d.Error(source, $"'actors.{actor}': 'strength', 'resistance' and 'endurance' must be > 0.");
            if (values.PressRate is < 0f || values.Reaction is < 0f) d.Error(source, $"'actors.{actor}': 'pressRate' and 'reaction' must be 0 or more.");
        }
    }

    /// <summary>ACTION-04/E3b: the resistance to punches.</summary>
    private static void ValidatePunches(PunchSettings punches, DefinitionSet defs, DiagnosticList d, string source)
    {
        if (!float.IsFinite(punches.Stagger) || punches.Stagger <= 0f) d.Error(source, "'stagger' must be > 0.");
        // Otherwise punches just slow enough for the balance to come back could hold a character for ever without a fall.
        if (!float.IsFinite(punches.Recovery) || punches.Recovery <= punches.Stagger) d.Error(source, "'recovery' must be longer than 'stagger'.");
        if (!float.IsFinite(punches.Recoil) || punches.Recoil < 0f) d.Error(source, "'recoil' must be 0 or more.");
        foreach ((string level, float kept) in punches.SpeedKept ?? [])
        {
            if (!TopDown.Core.Difficulty.DifficultyKeys.Levels.Contains(level)) d.Error(source, $"'speedKept.{level}': unknown level. Known: {string.Join(", ", TopDown.Core.Difficulty.DifficultyKeys.Levels)}.");
            if (!(kept >= 0f && kept <= 1f)) d.Error(source, $"'speedKept.{level}' must be between 0 and 1.");
        }

        if (punches.Actors is null) { punches.Actors = new(); d.Error(source, "'actors' must be an object."); }
        foreach ((string actor, ActorPunchSettings? values) in punches.Actors)
        {
            if (values is null) { d.Error(source, $"'actors.{actor}' must be an object."); continue; }
            if (actor != PunchSettings.DefaultKey && !defs.Actors.ContainsKey(actor)) d.Warning(source, $"'actors.{actor}': no such character.");
            if (values.Impact is { } impact && !(float.IsFinite(impact) && impact > 0f)) d.Error(source, $"'actors.{actor}': 'impact' must be > 0.");
            if (values.Balance is { } balance && !(float.IsFinite(balance) && balance > 0f)) d.Error(source, $"'actors.{actor}': 'balance' must be > 0.");
            foreach ((string level, float at) in values.BalanceAt ?? [])
            {
                if (level == TopDown.Core.Difficulty.DifficultyKeys.Normal || !TopDown.Core.Difficulty.DifficultyKeys.Levels.Contains(level))
                    d.Error(source, $"'actors.{actor}.balanceAt.{level}': known levels are easy, hard and extreme ('balance' is the value of Normal).");
                if (!(float.IsFinite(at) && at > 0f)) d.Error(source, $"'actors.{actor}.balanceAt.{level}' must be > 0.");
            }

            if (actor == "player" && values.BalanceAt is { Count: > 0 })
                d.Warning(source, $"'actors.{actor}.balanceAt' is never read: the levels do not change the balance of the player ('balance' does).");
            if (values.Stagger is { } stagger) Staggers("stagger", stagger);
            foreach ((string level, float at) in values.StaggerAt ?? [])
            {
                if (level == TopDown.Core.Difficulty.DifficultyKeys.Normal || !TopDown.Core.Difficulty.DifficultyKeys.Levels.Contains(level))
                    d.Error(source, $"'actors.{actor}.staggerAt.{level}': known levels are easy, hard and extreme ('stagger' is the value of Normal).");
                Staggers($"staggerAt.{level}", at);
            }

            // From the recovery on, one enemy alone could never floor it. A little below, the swing itself can still be too late.
            if (values.Respite is { } respite && !(respite >= 0f && respite < punches.Recovery)) d.Error(source, $"'actors.{actor}.respite' must be 0 or more, and shorter than 'recovery'.");

            void Staggers(string key, float seconds)
            {
                if (!(float.IsFinite(seconds) && seconds > 0f)) d.Error(source, $"'actors.{actor}.{key}' must be > 0.");
                else if (seconds >= punches.Recovery) d.Error(source, $"'recovery' must be longer than 'actors.{actor}.{key}'.");
            }
        }
    }

    /// <summary>Roles the ACTION-03/E1 floor rules give pose keys to (see GroundSystem.PoseKeys).</summary>
    private static readonly string[] KnownPoseRoles =
        ["duo.holder", "duo.striker", "struggle.attacker", "struggle.defender", "counter.kneel", "counter.projection", "counter.leg", "counter.second", "counter.push",
         TopDown.Core.Ground.GroundSystem.RecoverKey, "counter.reversal"];

    /// <summary>Feedback cues the ACTION-03/E2 presentation plays (see PlayScreen): one per counter-attack.</summary>
    internal static readonly string[] KnownFeedbackCues =
        ["counter.kneel", "counter.projection", "counter.leg", "counter.second", "counter.push", "counter.reversal"];

    /// <summary>ACTION-03/E2: every sound a feedback cue names exists in the assets.</summary>
    private static void ValidateFeedback(TopDown.Core.Ground.GroundSettings ground, AssetCatalog assets, DiagnosticList d, string source)
    {
        foreach ((string cue, var feedback) in ground.Feedback)
            Sound(assets, d, $"{source} (feedback.{cue})", [.. feedback.Impact, .. feedback.Voice, .. feedback.Recover]);
    }

    /// <summary>
    /// ACTION-03/E3: the charter of impacts. Its values are presentation timings and sizes: the trial ranges of the
    /// mandate are not enforced (they are values to try), only what would break the drawing or the sound.
    /// </summary>
    private static void ValidateImpacts(TopDown.Core.Presentation.Impacts.ImpactCharter charter, AssetCatalog assets, DiagnosticList d, string source)
    {
        foreach ((string name, var c) in charter.Classes)
        {
            string where = $"{source} (classes.{name})";
            if (c.Anticipation < 0f || c.Accent < 0f || c.Motion <= 0f || c.Fall < 0f || c.Settle <= 0f)
                d.Error(where, "'anticipation', 'accent' and 'fall' must be >= 0, 'motion' and 'settle' > 0.");
            if (c.Lunge < 0f || c.Recoil < 0f || c.Lift < 0f || c.Spin < 0f || c.Shake < 0f || c.Dust < 0 || c.Volume < 0f)
                d.Error(where, "'lunge', 'recoil', 'lift', 'spin', 'shake', 'dust' and 'volume' must be >= 0.");
            if (c.Squash is < 0f or >= 1f) d.Error(where, "'squash' must be from 0 to less than 1.");
            if (c.Flash is < 0f or > 1f) d.Error(where, "'flash' must be from 0 to 1.");
            if (c.Fallback is { } fallback && !charter.Classes.ContainsKey(fallback)) d.Error(where, $"'fallback': unknown class '{fallback}'.");
            foreach (List<string> layer in c.Sounds.Layers()) Sound(assets, d, where, [.. layer]);
        }

        foreach ((string key, var mapped) in charter.Events)
        {
            string where = $"{source} (events.{key})";
            if (!TopDown.Core.Presentation.Impacts.ImpactCharter.KnownEvents.Contains(key))
                d.Warning(where, $"Unknown event '{key}' (never played). Known: {string.Join(", ", TopDown.Core.Presentation.Impacts.ImpactCharter.KnownEvents)}.");
            if (!charter.Classes.ContainsKey(mapped.Class)) d.Error(where, $"'class': unknown class '{mapped.Class}'.");
            if (!TopDown.Core.Presentation.Impacts.ImpactEvent.Reactions.Contains(mapped.Reaction))
                d.Error(where, $"'reaction': unknown reaction '{mapped.Reaction}'. Known: {string.Join(", ", TopDown.Core.Presentation.Impacts.ImpactEvent.Reactions)}.");
            if (mapped.Sounds is { } own) foreach (List<string> layer in own.Layers()) Sound(assets, d, where, [.. layer]);
        }

        var rhythm = charter.Rhythm;
        if (rhythm.Jab < 0f || rhythm.Hold < 0f || rhythm.Oppose < 0f || rhythm.Twist < 0f || rhythm.Tremble < 0f || rhythm.Rise < 0f || rhythm.Settle <= 0f
            || rhythm.RateFull <= 0f || rhythm.Floor is < 0f or > 1f || rhythm.ScuffleInterval < 0f || rhythm.EffortInterval < 0f || rhythm.BreathInterval < 0f || rhythm.Volume < 0f)
            d.Error($"{source} (rhythm)", "Rhythm sizes, intervals and volume must be >= 0, 'settle' and 'rateFull' > 0, 'floor' from 0 to 1.");
        Sound(assets, d, $"{source} (rhythm)", [.. rhythm.Scuffle, .. rhythm.Attack, .. rhythm.Defend, .. rhythm.Breath]);

        var audio = charter.Audio;
        if (audio.Window <= 0f || audio.MaxPerWindow < 1 || audio.MaxPerActor < 1 || audio.Reserve < 0 || audio.Reserve >= audio.MaxPerWindow || audio.VoiceDelay < 0f)
            d.Error($"{source} (audio)", "'window' > 0, 'maxPerWindow' and 'maxPerActor' >= 1, 'reserve' from 0 to less than 'maxPerWindow', 'voiceDelay' >= 0.");
        if (charter.DuoStagger < 0f) d.Error(source, "'duoStagger' must be >= 0.");

        var stress = charter.Stress;
        if (stress.Rise <= 0f || stress.Fall <= 0f || stress.SlowBeat <= 0f || stress.FastBeat <= 0f || stress.FastBeat > stress.SlowBeat
            || stress.Threshold is < 0f or >= 1f || stress.Vignette is < 0f or > 1f || stress.Tremor < 0f || stress.Kick < 0f || stress.KickDecay <= 0f || stress.Volume < 0f)
            d.Error($"{source} (stress)", "'rise', 'fall', 'slowBeat', 'fastBeat' and 'kickDecay' > 0 with 'fastBeat' <= 'slowBeat', 'threshold' from 0 to less than 1, 'vignette' from 0 to 1, 'tremor', 'kick' and 'volume' >= 0.");
        // ACTION-03/E4: the red never hides the scene. A veil above 0.6 or edges taking more than 70 % of the middle are refused.
        if (stress.DangerFrom is < 0f or >= 1f || stress.DangerPair is < 0f or > 1f || stress.DangerExecuted is < 0f or > 1f
            || stress.DangerRise <= 0f || stress.DangerFall <= 0f || stress.Deepen is < 0f or > 1f || stress.Spread is < 0f or > 0.7f
            || stress.Veil is < 0f or > 0.6f || stress.VeilFrom is < 0f or >= 1f)
            d.Error($"{source} (stress)", "'dangerFrom' and 'veilFrom' from 0 to less than 1, 'dangerPair', 'dangerExecuted' and 'deepen' from 0 to 1, 'dangerRise' and 'dangerFall' > 0, 'spread' from 0 to 0.7, 'veil' from 0 to 0.6.");
        Sound(assets, d, $"{source} (stress)", [.. stress.Heartbeat]);
    }

    public static void Validate(ContentDatabase content)
    {
        DiagnosticList d = content.Diagnostics;
        DefinitionSet defs = content.Definitions;
        AssetCatalog assets = content.Assets;

        ValidateGame(content, d);
        ValidateAnimations(content.Assets, d);
        if (content.Fairness is { } fairness)
        {
            ValidateFairness(content, fairness.Settings, ContentLoader.FairnessFile, d);
            foreach ((string name, var preset) in fairness.Presets)
                ValidateFairness(content, preset, $"{ContentLoader.FairnessFile} (preset {name})", d);
        }
        if (defs.Punches is { } punches) ValidatePunches(punches, defs, d, ContentLoader.PunchesFile);
        else if (content.Difficulty is { } levels && levels.Levels.Values.Any(l => l.Coefficient(TopDown.Core.Difficulty.DifficultyKeys.Balance) != 1f))
            d.Warning(DifficultyLoader.File, $"'{TopDown.Core.Difficulty.DifficultyKeys.Balance}' has no effect: no pack brings a {ContentLoader.PunchesFile}.");
        if (content.Ground is { } ground)
        {
            ValidateGround(ground.Settings, defs, d, ContentLoader.GroundFile, content.Levels.Keys);
            ValidateFeedback(ground.Settings, assets, d, ContentLoader.GroundFile);
            foreach ((string name, var preset) in ground.Presets) ValidateGround(preset, defs, d, $"{ContentLoader.GroundFile} (preset {name})", content.Levels.Keys);
        }

        if (content.Impacts is { } impacts) ValidateImpacts(impacts, assets, d, ContentLoader.ImpactsFile);

        foreach (WeaponDefinition weapon in defs.Weapons.Values)
        {
            string source = $"weapon:{weapon.Id}";
            // Natural weapons (fists, claws) are never seen on their own.
            if (weapon.CanDrop || !string.IsNullOrEmpty(weapon.SpriteId)) Sprite(assets, d, source, weapon.SpriteId);
            if (!string.IsNullOrEmpty(weapon.HeldSprite)) Sprite(assets, d, source, weapon.HeldSprite);
            if (weapon.IsFirearm)
            {
                if (weapon.MagazineSize <= 0) d.Error(source, "A firearm needs 'magazineSize' > 0.");
                if (!string.IsNullOrEmpty(weapon.ProjectileSpriteId)) Sprite(assets, d, source, weapon.ProjectileSpriteId);
            }

            if (weapon.FireRate <= 0f) d.Error(source, "'fireRate' must be > 0.");
            if (weapon.AmmoType is not null && (!weapon.IsFirearm || weapon.ReloadTime <= 0f))
                d.Error(source, "'ammoType' is for firearms and needs a 'reloadTime' > 0.");
            if (weapon.Execution.Strikes < 1) d.Error(source, "'execution.strikes' must be at least 1.");
            if (weapon.Dismember is { } dismember)
            {
                if (dismember.Chance is < 0f or > 1f) d.Error(source, "'dismember.chance' must be between 0 and 1.");
                if (dismember.Count < 1) d.Error(source, "'dismember.count' must be at least 1.");
                foreach (string part in dismember.Parts)
                    if (!defs.Actors.Values.Any(a => a.Sprites.Parts.Any(p => p.Id == part)))
                        d.Warning(source, $"'dismember.parts': no character has a part '{part}'.");
            }

            if (weapon.WoundChance is < 0f or > 1f) d.Error(source, "'woundChance' must be between 0 and 1.");
            foreach (var (anatomy, variant) in weapon.Execution.Against)
            {
                if (variant.Strikes is < 1) d.Error(source, $"'execution.against.{anatomy}.strikes' must be at least 1.");
                if (!defs.Actors.Values.Any(a => a.Anatomy == anatomy))
                    d.Warning(source, $"'execution.against.{anatomy}': no character has this anatomy.");
            }
            if (weapon.Range <= 0f) d.Error(source, "'range' must be > 0.");
            Sound(assets, d, source, weapon.Sounds.Attack, weapon.Sounds.Hit, weapon.Sounds.Empty, weapon.Sounds.Pickup);
        }

        foreach (ActorDefinition actor in defs.Actors.Values)
        {
            string source = $"actor:{actor.Id}";
            if (actor.Health <= 0f) d.Error(source, "'health' must be > 0.");
            if (actor.Radius <= 1f) d.Error(source, "'radius' is too small.");
            Reference(defs.Weapons, d, source, "weapon", actor.WeaponId);
            Reference(defs.Weapons, d, source, "weapon", actor.NaturalWeaponId);
            Sprite(assets, d, source, actor.Sprites.Body);
            foreach (string? sprite in new[] { actor.Sprites.Legs, actor.Sprites.Down, actor.Sprites.Dead, actor.Sprites.Mount, actor.Sprites.Kick, actor.Sprites.Torso })
                if (sprite is not null) Sprite(assets, d, source, sprite);
            foreach (BodyPart part in actor.Sprites.Parts) Sprite(assets, d, source, part.Sprite);
            foreach ((string key, string sprite) in actor.Sprites.Animations)
                if (!assets.HasSprite(sprite)) d.Warning(source, $"Animation '{key}' uses unknown sprite '{sprite}'.");
            if (actor.Sprites.AnimationSet is { Length: > 0 } set && !assets.Animations.Keys.Any(id => id.StartsWith(set + ".", StringComparison.Ordinal)))
                d.Warning(source, $"Animation set '{set}' has no animation (ids starting with '{set}.').");
            if (actor.Sprites.Parts.Count > 0 && actor.Sprites.Torso is null)
                d.Warning(source, "'sprites.parts' needs 'sprites.torso' (the body without its parts).");
            Sound(assets, d, source, actor.Sounds.Death, actor.Sounds.Hurt, actor.Sounds.Alert, actor.Sounds.Idle, actor.Sounds.Leap);
            if (actor.Ai.Leap is { } leap && (leap.Speed <= 0f || leap.Distance <= 0f || leap.Range < leap.MinRange))
                d.Error(source, "'ai.leap' needs speed and distance > 0 and range >= minRange.");
            if (actor.Stamina is { Max: <= 0f }) d.Error(source, "'stamina.max' must be > 0.");
        }

        foreach (TileDefinition tile in defs.Tiles.Values)
        {
            string source = $"tile:{tile.Id}";
            if (!string.IsNullOrEmpty(tile.SpriteId)) Sprite(assets, d, source, tile.SpriteId);
            if (tile.Destructible && tile.BreaksInto is null) d.Warning(source, "Destructible tile without 'breaksInto' (becomes a bare floor).");
            Reference(defs.Tiles, d, source, "tile", tile.BreaksInto);
            Sound(assets, d, source, tile.BreakSound);
            if (tile.Thickness is < 0f) d.Error(source, "'thickness' must be >= 0 (0 or none: a full tile).");
            if (tile.Thickness is > 0f && tile.Layer != TileLayer.Wall) d.Warning(source, "'thickness' only applies to wall tiles.");
        }

        foreach (DoorDefinition door in defs.Doors.Values)
        {
            Sprite(assets, d, $"door:{door.Id}", door.SpriteId);
            Sound(assets, d, $"door:{door.Id}", door.HitSound);
            if (door.Bounce is < 0f or > 1f) d.Error($"door:{door.Id}", "'bounce' must be between 0 and 1.");
        }

        foreach (ModifierDefinition modifier in defs.Modifiers.Values)
            Reference(defs.Weapons, d, $"modifier:{modifier.Id}", "weapon", modifier.StartingWeaponId);

        foreach (ThemeDefinition theme in content.Themes.Values)
        {
            if (!assets.Fonts.ContainsKey(theme.Ui.Font)) d.Warning($"theme:{theme.Id}", $"Unknown font '{theme.Ui.Font}'.");
        }

        foreach (LevelDefinition level in content.Levels.Values)
        {
            int errorsBefore = d.Errors.Count();
            ValidateLevel(content, level, d);
            if (d.Errors.Count() > errorsBefore) content.InvalidLevels.Add(level.Id);
        }

        ValidateLocales(content, d);
    }

    private static void ValidateFairness(ContentDatabase content, TopDown.Core.Fairness.FairnessSettings fairness, string source, DiagnosticList d)
    {
        if (fairness.Framing.Levels.Count == 0 || fairness.Framing.Levels.Any(level => level <= 0f))
            d.Error(source, "'framing.levels' needs at least one height, all > 0.");
        if (fairness.Framing.ReferenceAspect <= 0f) d.Error(source, "'framing.referenceAspect' must be > 0.");
        var threats = fairness.Threats;
        if (threats.MaxViewHeight <= 0f) d.Error(source, "'threats.maxViewHeight' must be > 0.");
        if (threats.Margin < 0f || threats.Hysteresis < 0f || threats.HoldTime < 0f || threats.WidenTime < 0f || threats.NarrowTime < 0f)
            d.Error(source, "'threats' margin, hysteresis and times must be >= 0.");
        if (fairness.Engagement.SteadyTime > fairness.Engagement.PrepareTime)
            d.Warning(source, "'engagement.steadyTime' is longer than 'prepareTime': the aim never follows the target.");
        foreach ((string level, var zones) in fairness.Zones)
        {
            if (!content.Levels.TryGetValue(level, out LevelDefinition? definition))
            {
                d.Warning(source, $"'zones' names unknown level '{level}'.");
                continue;
            }

            int width = definition.Map.Count == 0 ? 0 : definition.Map.Max(row => row.Length);
            foreach (var zone in zones)
            {
                if (zone.ViewHeight <= 0f || zone.Width <= 0f || zone.Height <= 0f)
                    d.Error(source, $"Zone '{zone.Id}' of '{level}' needs a size and a 'viewHeight' > 0.");
                if (zone.X < 0f || zone.Y < 0f || zone.X + zone.Width > width || zone.Y + zone.Height > definition.Map.Count)
                    d.Warning(source, $"Zone '{zone.Id}' of '{level}' reaches outside the map.");
            }
        }

        Sound(content.Assets, d, source, fairness.Cues.AimSound, fairness.Cues.SteadySound);
    }

    private static void ValidateGame(ContentDatabase content, DiagnosticList d)
    {
        GameSettings game = content.Game;
        if (!content.Definitions.Weapons.ContainsKey(game.Rules.UnarmedWeaponId))
            d.Error("game.json", $"rules.unarmedWeaponId '{game.Rules.UnarmedWeaponId}' is not a known weapon.");
        if (!content.Themes.ContainsKey(game.Theme)) d.Error("game.json", $"Unknown theme '{game.Theme}'.");
        if (game.Campaign.Count == 0) d.Warning("game.json", "The campaign is empty.");
        foreach (string id in game.Campaign)
            if (!content.Levels.ContainsKey(id)) d.Error("game.json", $"The campaign references unknown level '{id}'.");
        foreach (string id in game.ExtraLevels)
            if (!content.Levels.ContainsKey(id)) d.Error("game.json", $"'extraLevels' references unknown level '{id}'.");
        if (!content.Locales.ContainsKey(game.FallbackLanguage)) d.Error("game.json", $"No texts for the fallback language '{game.FallbackLanguage}'.");
        Sound(content.Assets, d, "game.json", game.MenuMusic);
        GameSounds s = game.Sounds;
        Sound(content.Assets, d, "game.json", s.UiMove, s.UiSelect, s.Pickup, s.Throw, s.Bounce, s.Impact, s.Footstep,
            s.ObjectiveComplete, s.LevelComplete, s.Crush, s.Tear, s.Transmission, s.Reload, s.Heal);
    }

    private static void ValidateLevel(ContentDatabase content, LevelDefinition level, DiagnosticList d)
    {
        string source = $"level:{level.Id}";
        DefinitionSet defs = content.Definitions;
        if (level.Map.Count == 0)
        {
            d.Error(source, "The map is empty.");
            return;
        }

        if (level.TileSize <= 0f)
        {
            d.Error(source, "'tileSize' must be > 0.");
            return;
        }

        foreach ((string symbol, string tileId) in level.Legend)
        {
            if (symbol.Length != 1) d.Error(source, $"Legend key '{symbol}' must be a single character.");
            if (tileId != TileDefinition.Void.Id && !defs.Tiles.ContainsKey(tileId)) d.Error(source, $"Legend '{symbol}' uses unknown tile '{tileId}'.");
        }

        foreach ((string symbol, LevelDoorSymbol door) in level.DoorSymbols)
        {
            if (symbol.Length != 1) d.Error(source, $"Door symbol '{symbol}' must be a single character.");
            if (level.Legend.ContainsKey(symbol)) d.Error(source, $"'{symbol}' is both a legend tile and a door symbol.");
            if (!defs.Tiles.ContainsKey(door.Tile)) d.Error(source, $"Door symbol '{symbol}' uses unknown tile '{door.Tile}'.");
            Reference(defs.Doors, d, source, "door", door.Door);
        }

        // Thin walls only join along rows and columns: two walls touching at a corner leave a gap between them.
        TileDefinition? TileOf(int x, int y)
        {
            if (y < 0 || y >= level.Map.Count || x < 0 || x >= level.Map[y].Length) return null;
            return level.Legend.TryGetValue(level.Map[y][x].ToString(), out string? id) && defs.Tiles.TryGetValue(id, out TileDefinition? t) ? t : null;
        }

        bool WallOrDoor(int x, int y) =>
            TileOf(x, y) is { Layer: TileLayer.Wall } || (y >= 0 && y < level.Map.Count && x >= 0 && x < level.Map[y].Length
                && level.DoorSymbols.ContainsKey(level.Map[y][x].ToString()));

        for (int y = 0; y < level.Map.Count; y++)
        {
            for (int x = 0; x < level.Map[y].Length; x++)
            {
                string symbol = level.Map[y][x].ToString();
                if (symbol != " " && !level.Legend.ContainsKey(symbol) && !level.DoorSymbols.ContainsKey(symbol))
                    d.Error(source, $"Map character '{symbol}' at ({x}, {y}) is not in the legend.");
                if (TileOf(x, y) is not { Thickness: > 0f }) continue;
                foreach (int dx in new[] { -1, 1 })
                {
                    if (WallOrDoor(x + dx, y + 1) && !WallOrDoor(x + dx, y) && !WallOrDoor(x, y + 1))
                        d.Warning(source, $"Thin walls at ({x}, {y}) and ({x + dx}, {y + 1}) only touch at a corner: there is a gap between them.");
                }
            }
        }

        var position = new PositionChecker(level, defs, d, source);
        Reference(defs.Actors, d, source, "actor", level.Player.Definition);
        Reference(defs.Weapons, d, source, "weapon", NullIfNone(level.Player.WeaponId));
        position.Check(level.Player.Position, "player start");

        var tags = new HashSet<string>(StringComparer.Ordinal);
        var actorIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (LevelActor actor in level.Actors)
        {
            Reference(defs.Actors, d, source, "actor", actor.Definition);
            Reference(defs.Weapons, d, source, "weapon", NullIfNone(actor.WeaponId));
            position.Check(actor.Position, $"actor '{actor.Id ?? actor.Definition}'");
            foreach (Vector2 point in actor.Patrol) position.Check(point, $"patrol point of '{actor.Id ?? actor.Definition}'");
            if (actor.Behavior == AiBehavior.Patrol && actor.Patrol.Count == 0)
                d.Warning(source, $"Actor '{actor.Id ?? actor.Definition}' patrols but has no 'patrol' points.");
            if (actor.Tag is not null) tags.Add(actor.Tag);
            if (actor.Id is not null && !actorIds.Add(actor.Id)) d.Error(source, $"Actor id '{actor.Id}' is used twice.");
        }

        foreach (LevelWeapon weapon in level.Weapons)
        {
            Reference(defs.Weapons, d, source, "weapon", weapon.Definition);
            position.Check(weapon.Position, $"weapon '{weapon.Definition}'");
        }

        var doorIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (LevelDoor door in level.Doors)
        {
            Reference(defs.Doors, d, source, "door", door.Definition);
            if (door.Tile.X < 0 || door.Tile.Y < 0 || door.Tile.X >= level.Width || door.Tile.Y >= level.Height)
                d.Error(source, $"Door at {door.Tile} is outside the map.");
            if (door.Id is not null) doorIds.Add(door.Id);
        }

        foreach (LevelProp prop in level.Props) Sprite(content.Assets, d, source, prop.Sprite);
        foreach (LevelDecor decor in level.Decor) Sprite(content.Assets, d, source, decor.Sprite);
        foreach (LevelRoof roof in level.Roofs)
        {
            Sprite(content.Assets, d, source, roof.Sprite);
            if (roof.Width <= 0f || roof.Height <= 0f) d.Error(source, "A roof needs a width and a height.");
        }
        foreach (LevelItem item in level.Items)
        {
            Sprite(content.Assets, d, source, item.Sprite);
            position.Check(item.Position, $"item '{item.Id}'");
        }

        foreach (LevelInteractable interactable in level.Interactables)
        {
            Sprite(content.Assets, d, source, interactable.Sprite);
            if (interactable.UsedSprite is not null) Sprite(content.Assets, d, source, interactable.UsedSprite);
            position.Check(interactable.Position, $"interactable '{interactable.Id}'");
        }

        // Mission items: from items without loot, and from any loot entry.
        var missionItems = new HashSet<string>(StringComparer.Ordinal);
        IEnumerable<LootEntry> allLoot = level.Player.Inventory
            .Concat(level.Items.SelectMany(i => i.Loot))
            .Concat(level.Interactables.SelectMany(i => i.Loot));
        foreach (LevelItem item in level.Items.Where(i => i.Loot.Count == 0)) missionItems.Add(item.Id);
        foreach (LootEntry loot in allLoot)
        {
            if (loot.Item is not null) missionItems.Add(loot.Item);
            Reference(defs.Weapons, d, source, "weapon", loot.Weapon);
            if (loot.Ammo is not null && !defs.Weapons.Values.Any(w => w.AmmoType == loot.Ammo))
                d.Warning(source, $"Loot gives ammunition '{loot.Ammo}' that no weapon uses.");
            if (loot.Ammo is null && loot.Medkits <= 0 && loot.Weapon is null && loot.Item is null)
                d.Warning(source, "A loot entry gives nothing.");
        }

        foreach ((string name, LevelZone zone) in level.Zones)
        {
            if (zone.Width <= 0 || zone.Height <= 0) d.Error(source, $"Zone '{name}' has an empty size.");
        }

        if (level.Objectives.Count == 0) d.Warning(source, "No objectives: the level can never be completed.");
        foreach (ObjectiveDefinition objective in level.Objectives)
        {
            switch (objective.Type)
            {
                case ObjectiveType.ReachZone when objective.Zone is null || !level.Zones.ContainsKey(objective.Zone):
                    d.Error(source, $"Objective 'reachZone' uses unknown zone '{objective.Zone}'.");
                    break;
                case ObjectiveType.Collect when objective.Target is null || !missionItems.Contains(objective.Target):
                    d.Error(source, $"Objective 'collect' uses unknown item '{objective.Target}'.");
                    break;
                case ObjectiveType.Activate when !level.Interactables.Any(i => i.Id == objective.Target):
                    d.Error(source, $"Objective 'activate' uses unknown interactable '{objective.Target}'.");
                    break;
                case ObjectiveType.Survive when objective.Duration <= 0f:
                    d.Error(source, "Objective 'survive' needs a 'duration' > 0.");
                    break;
                case ObjectiveType.EliminateAll when objective.Tag is not null && !tags.Contains(objective.Tag):
                    d.Warning(source, $"Objective 'eliminateAll' uses tag '{objective.Tag}' that no actor has.");
                    break;
            }

            if (objective.Requires is not null && !missionItems.Contains(objective.Requires))
                d.Error(source, $"Objective requires item '{objective.Requires}' that nothing in the level gives.");
        }

        foreach (TriggerDefinition trigger in level.Triggers)
        {
            switch (trigger.On)
            {
                case TriggerCondition.EnterZone when !level.Zones.ContainsKey(trigger.Subject):
                    d.Error(source, $"Trigger uses unknown zone '{trigger.Subject}'.");
                    break;
                case TriggerCondition.Activated when !level.Interactables.Any(i => i.Id == trigger.Subject):
                    d.Error(source, $"Trigger uses unknown interactable '{trigger.Subject}'.");
                    break;
                case TriggerCondition.ObjectiveCompleted when !int.TryParse(trigger.Subject, out int index) || index < 0 || index >= level.Objectives.Count:
                    d.Error(source, $"Trigger uses unknown objective index '{trigger.Subject}'.");
                    break;
                case TriggerCondition.Collected when !missionItems.Contains(trigger.Subject):
                    d.Error(source, $"Trigger uses unknown item '{trigger.Subject}'.");
                    break;
            }

            foreach (TriggerAction action in trigger.Actions)
            {
                if (action.Type is TriggerActionType.ActivateTag or TriggerActionType.AlertTag && (action.Tag is null || !tags.Contains(action.Tag)))
                    d.Warning(source, $"Trigger action '{action.Type}' uses tag '{action.Tag}' that no actor has.");
                if (action.Type == TriggerActionType.UnlockDoor && (action.Door is null || !doorIds.Contains(action.Door)))
                    d.Error(source, $"Trigger action 'unlockDoor' uses unknown door '{action.Door}'.");
                if (action.Type is TriggerActionType.PlaySound or TriggerActionType.Transmission) Sound(content.Assets, d, source, action.Sound);
                if (action.Type == TriggerActionType.Spawn)
                {
                    if (action.Definition is null || !defs.Actors.ContainsKey(action.Definition))
                        d.Error(source, $"Trigger action 'spawn' uses unknown character '{action.Definition}'.");
                    position.Check(action.Position, $"spawn of '{action.Definition}'");
                    if (action.Tag is not null) tags.Add(action.Tag);
                }
            }
        }

        Sound(content.Assets, d, source, level.Music, level.Ambience);
    }

    private static void ValidateLocales(ContentDatabase content, DiagnosticList d)
    {
        if (!content.Locales.TryGetValue(content.Game.FallbackLanguage, out var reference)) return;
        foreach ((string language, var table) in content.Locales)
        {
            if (language == content.Game.FallbackLanguage) continue;
            List<string> missing = reference.Keys.Where(key => !table.ContainsKey(key)).Order(StringComparer.Ordinal).ToList();
            if (missing.Count > 0)
                d.Warning($"locale:{language}", $"{missing.Count} text(s) missing, '{content.Game.FallbackLanguage}' is used instead: {string.Join(", ", missing.Take(8))}{(missing.Count > 8 ? "…" : "")}");
        }
    }

    private static string? NullIfNone(string? weaponId) => weaponId == "none" ? null : weaponId;

    private static void Reference<T>(IReadOnlyDictionary<string, T> table, DiagnosticList d, string source, string kind, string? id)
    {
        if (id is not null && !table.ContainsKey(id)) d.Error(source, $"Unknown {kind} '{id}'.");
    }

    /// <summary>Frames, durations and attach points of every animation must line up.</summary>
    private static void ValidateAnimations(AssetCatalog assets, DiagnosticList d)
    {
        foreach ((string id, AnimationDefinition animation) in assets.Animations)
        {
            string source = $"animation:{id}";
            if (!assets.Textures.ContainsKey(animation.Texture)) d.Error(source, $"Unknown texture '{animation.Texture}'.");
            if (animation.FrameWidth <= 0 || animation.FrameHeight <= 0) d.Error(source, "'frameWidth' and 'frameHeight' must be > 0.");
            int frames = animation.Frames.Count;
            if (animation.Durations.Count > 0 && frames > 0 && animation.Durations.Count != frames)
                d.Error(source, $"'durations' has {animation.Durations.Count} values for {frames} frames.");
            if (animation.Durations.Any(t => t <= 0f)) d.Error(source, "Every duration must be > 0.");
            foreach ((string name, List<float[]> points) in animation.Attach)
            {
                if (frames > 0 && points.Count != frames)
                    d.Error(source, $"Attach point '{name}' has {points.Count} entries for {frames} frames.");
                if (points.Any(p => p.Length < 3)) d.Error(source, $"Attach point '{name}': each entry is [x, y, angle] or [x, y, angle, over].");
            }
        }
    }

    private static void Sprite(AssetCatalog assets, DiagnosticList d, string source, string id)
    {
        if (string.IsNullOrEmpty(id)) d.Warning(source, "No sprite id.");
        else if (!assets.HasSprite(id)) d.Warning(source, $"Unknown sprite '{id}' (a placeholder will be drawn).");
    }

    private static void Sound(AssetCatalog assets, DiagnosticList d, string source, params string?[] ids)
    {
        foreach (string? id in ids)
            if (id is not null && !assets.Sounds.ContainsKey(id)) d.Warning(source, $"Unknown sound '{id}'.");
    }

    /// <summary>Warns about objects placed outside the map or inside solid tiles.</summary>
    private sealed class PositionChecker(LevelDefinition level, DefinitionSet defs, DiagnosticList d, string source)
    {
        public void Check(Vector2 position, string what)
        {
            // Same rounding as LevelDefinition.ToWorld: x.5 belongs to the next tile.
            int x = (int)MathF.Floor(position.X + 0.5f);
            int y = (int)MathF.Floor(position.Y + 0.5f);
            if (x < 0 || y < 0 || y >= level.Map.Count || x >= level.Map[y].Length)
            {
                d.Error(source, $"The {what} at {position} is outside the map.");
                return;
            }

            if (level.Legend.TryGetValue(level.Map[y][x].ToString(), out string? tileId)
                && defs.Tiles.TryGetValue(tileId, out TileDefinition? tile) && tile.BlocksMovement)
                d.Warning(source, $"The {what} at {position} is inside a solid tile ('{tileId}').");
        }
    }
}
