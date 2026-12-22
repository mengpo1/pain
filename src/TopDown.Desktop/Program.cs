using System.Globalization;
using TopDown.Desktop;

LaunchOptions options;
try
{
    options = ParseArguments(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    PrintUsage();
    return 2;
}

using var game = new GameHost(options);
game.Run();
return 0;

static LaunchOptions ParseArguments(string[] args)
{
    var options = new LaunchOptions();
    for (int i = 0; i < args.Length; i++)
    {
        string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value after {args[i]}.");
        switch (args[i])
        {
            case "--content": options.ContentRoot = Value(); break;
            case "--mods": options.ModsRoot = Value(); break;
            case "--profile": options.Profile = Value(); break;
            case "--mod": options.ExtraMods.Add(Value()); break;
            case "--level": options.Level = Value(); break;
            case "--lang": options.Language = Value(); break;
            case "--screenshot": options.Screenshot = Value(); break;
            case "--frames": options.Frames = int.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--record-from": options.RecordFrom = int.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--autopilot": options.Autopilot = true; break;
            case "--modifier": options.Modifier = Value(); break;
            case "--difficulty": options.Difficulty = Value(); break;
            case "--mute": options.Mute = true; break;
            case "--debug": options.DebugLayers.AddRange(Value().Split(',')); break;
            case "--variant": options.Variant = Value(); break;
            case "--preset": options.Preset = Value(); break;
            case "--pixel-zoom": options.PixelZoom = Value(); break;
            case "--ground":
                string ground = Value();
                options.Ground = ground switch
                {
                    "on" => true,
                    "off" => false,
                    _ => throw new ArgumentException($"--ground expects 'on' or 'off', not '{ground}'."),
                };
                break;
            case "--ground-preset": options.GroundPreset = Value(); break;
            case "--ground-prefer": options.GroundPrefer = Value(); break;
            case "--ground-duo": options.GroundDuo = Value(); break;
            case "--ground-reversal": options.GroundReversal = Value(); break;
            case "--ground-fx": options.GroundFx = Value(); break;
            case "--ground-rival": options.GroundRival = float.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--pause-at": options.PauseAt = float.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--stress-red": options.StressRed = float.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--mash": options.Mash = float.Parse(Value(), CultureInfo.InvariantCulture); break;
            case "--passive": options.Autopilot = true; options.Passive = true; break;
            case "--size":
                string[] size = Value().Split('x');
                options.Width = int.Parse(size[0], CultureInfo.InvariantCulture);
                options.Height = int.Parse(size[1], CultureInfo.InvariantCulture);
                break;
            case "--help":
            case "-h":
                PrintUsage();
                Environment.Exit(0);
                break;
            default: throw new ArgumentException($"Unknown option '{args[i]}'.");
        }
    }

    return options;
}

static void PrintUsage() => Console.WriteLine("""
    Usage: TopDown [options]
      --profile <id>      content profile from Content/profiles.json (e.g. action, noct)
      --mod <id>          also load this installed mod (repeatable)
      --level <id>        start this level directly
      --lang <code>       language (fr, en…)
      --content <dir>     content folder (default: next to the executable)
      --mods <dir>        mods folder (default: next to the executable)
      --size <WxH>        window size
      --mute              no audio
      --autopilot         the game plays itself (testing)
      --modifier <id>     play with this modifier (overrides the saved choice)
      --difficulty <name> ACTION-04 pack: difficulty level for this session (easy, normal, hard, extreme), in place of the
                          one saved for the profile, which is kept; Normal with a warning if the pack has no such level
      --ground <on|off>   ACTION-03 prototype pack: its floor rules, or the base rules on the same scenes
      --ground-preset <n> ACTION-03 prototype pack: a preset of its ground.json
      --ground-prefer <p> ACTION-03 prototype pack: preferred execution position (lateral, mounted)
      --ground-duo <c>    ACTION-03/E1 pack: configuration a pair prefers (lateralPair, holdAndStrike, doubleHold)
      --ground-rival <s>  ACTION-03/E1 pack: the J test key acts by itself <s> seconds into each attempt
      --ground-reversal <m> ACTION-03/E2 pack: reversal mode (off, contextual, explicit)
      --ground-fx <m>       ACTION-03/E3 pack: accents of impacts.json (all, visual, sound, off)
      --pause-at <s>        ACTION-03/E4 pack: the game pauses by itself <s> seconds into each attempt, for one second
      --stress-red <0..1>   ACTION-03/E4 pack: how much of the stress red is drawn (in place of the setting)
      --mash <rate>       with --autopilot: presses per second on the floor and in a struggle (default 7)
      --passive           autopilot that stands still and only presses on the floor (the victim's side)
      --frames <n>        quit after n frames (testing)
      --screenshot <png>  with --frames: save the last frame
      --debug <layers>    debug layers on at start, comma separated: panel, hitboxes, attacks, ai, noises, collisions, aim, framing
      --variant <A|B|C|D> framing experiment: reference, framing only, framing and engagement, threats in sight
      --preset <name>     framing experiment: preset of fairness.json to start with
      --pixel-zoom <mode> framing experiment: integer, nearest, sharp, bilinear or screen
      --record-from <n>   with --screenshot and --frames: also save every frame from n on (60 per game second)
    """);
