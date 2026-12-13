import subprocess, sys, os
ROOT='/home/claude/pain'
TF='src/TopDown.Core/Fairness/ThreatFraming.cs'
RT='src/TopDown.Core/Fairness/FairnessRuntime.cs'
M=[
 ("M01 un fusil vide compte", TF, "return actor.Weapon is { Definition.IsFirearm: true, IsEmpty: false };", "return actor.Weapon is { Definition.IsFirearm: true };"),
 ("M02 toute arme compte (mêlée)", TF, "return actor.Weapon is { Definition.IsFirearm: true, IsEmpty: false };", "return actor.Weapon is { IsEmpty: false };"),
 ("M03 alliés comptés", TF, "|| !actor.IsHostileTo(player)) return false;", ") return false;"),
 ("M04 morts comptés", TF, "if (actor.IsPlayer || !actor.IsAlive ||", "if (actor.IsPlayer ||"),
 ("M05 vision = ligne de tir (la vitre cache)", TF, "private const Blocking Sight = Blocking.Vision;", "private const Blocking Sight = Blocking.Vision | Blocking.Projectiles;"),
 ("M06 vision = mouvement (la table cache)", TF, "private const Blocking Sight = Blocking.Vision;", "private const Blocking Sight = Blocking.Vision | Blocking.Movement;"),
 ("M07 sans ligne de vue", TF, "bool visible = PlayerSees(actor);", "bool visible = true;"),
 ("M08 bords du corps ignorés", TF, "if (!_settings.BodySides) return false;", "if (!_settings.BodySides || actor.Radius > 0f) return false;"),
 ("M09 pas de maintien", TF, "if (visible || held.HiddenFor + dt > _settings.HoldTime || _settings.HoldTime <= 0f)", "if (held.HiddenFor >= 0f)"),
 ("M10 maintien sans fin", TF, "if (visible || held.HiddenFor + dt > _settings.HoldTime || _settings.HoldTime <= 0f)", "if (visible)"),
 ("M11 caché peut élargir", TF, "float scale = MathF.Min(ScaleFor(held.Position - player.Position), held.HeldScale);", "float scale = ScaleFor(held.Position - player.Position);"),
 ("M12 caché suit la position réelle", TF, "float scale = MathF.Min(ScaleFor(held.Position - player.Position), held.HeldScale);", "float scale = MathF.Min(ScaleFor(actor.Position - player.Position), held.HeldScale);"),
 ("M13 mort en vue maintenue", TF, "if (visible || held.HiddenFor", "if (held.HiddenFor"),
 ("M14 sans hystérésis", TF, "|| Demand > Goal || Demand < Goal - band) Goal = Demand;", "|| true) Goal = Demand;"),
 ("M15 pas de retour au repos sans menace lointaine", TF, "if (_threats.Count == 0 || Demand <= 1f ||", "if (_threats.Count == 0 ||"),
 ("M16 durées inversées", TF, "float time = target < zoom ? _settings.WidenTime : _settings.NarrowTime;", "float time = target < zoom ? _settings.NarrowTime : _settings.WidenTime;"),
 ("M17 transition instantanée", TF, "if (time <= 0f)\n", "if (time <= 1f)\n"),
 ("M18 sans plafond", TF, "Demand = MathF.Min(demand, MaxScale);", "Demand = demand;"),
 ("M19 portée de l'arme toujours", TF, "ThreatReach.Engagement => actor.Brain is { } brain ? MathF.Min(weapon, brain.VisionRange) : weapon,", "ThreatReach.Engagement => weapon,"),
 ("M20 sans marge", TF, "float margin = _settings.Margin;\n        return MathF.Max(1f,", "float margin = 0f;\n        return MathF.Max(1f,"),
 ("M21 axes confondus", TF, "(MathF.Abs(offset.Y) + margin) / half.Y", "(MathF.Abs(offset.Y) + margin) / half.X"),
 ("M22 D actif en A", RT, "if (ThreatFramingActive) Threats.Update(dt);", "Threats.Update(dt);"),
 ("M23 le cadrage tire un nombre aléatoire", TF, "        PreviousScale = Scale;\n        _threats.Clear();", "        PreviousScale = Scale;\n        _world.Random.Next();\n        _threats.Clear();"),
 ("M24 le cadrage pousse l'ennemi", TF, "                seen.Position = actor.Position;", "                seen.Position = actor.Position;\n                actor.Position += new Vector2(0.001f, 0f);"),
 ("M25 centre: pas de partage quand ça ne tient pas", TF, "        if (min.X > max.X) min.X = max.X = (min.X + max.X) * 0.5f;", ""),
 ("M26 centre sans marge", TF, "        Vector2 min = high + new Vector2(margin) - halfSize;", "        Vector2 min = high - halfSize;"),
 ("M27 l'ennemi doit voir le joueur (orientation)", TF, "bool armed = IsArmedThreat(actor) && Vector2.Distance(actor.Position, player.Position) <= ReachOf(actor);", "bool armed = IsArmedThreat(actor) && actor.Brain is { CanSeeTarget: true } && Vector2.Distance(actor.Position, player.Position) <= ReachOf(actor);"),
 ("M29 l'élan continue au-delà du but", TF, "        if (_velocity * offset >= 0f) _velocity = 0f;\n", ""),
 ("M30 dépassement du but permis", TF, "if (next * offset < 0f || (MathF.Abs(next)", "if ((MathF.Abs(next)"),
 ("M28 cadrage mis à jour avant le pas", 'src/TopDown.Core/World/GameWorld.cs', "        Fairness?.AfterStep(dt);\n", ""),
 ("R1-M1 correction R1 retirée (code 82be61a)", TF, "        else if (_threats.Exists(t => !t.Visible)) Goal = MathF.Max(Demand, MathF.Min(Goal, Scale));\n", ""),
 ("R1-M2 bride sur les menaces visibles au lieu des cachées", TF, "_threats.Exists(t => !t.Visible)", "_threats.Exists(t => t.Visible)"),
 ("R1-M3 bride seulement sans aucune menace visible", TF, "_threats.Exists(t => !t.Visible)", "_threats.TrueForAll(t => !t.Visible)"),
 ("R1-M4 but non borné par l'échelle courante", TF, "Goal = MathF.Max(Demand, MathF.Min(Goal, Scale));", "Goal = MathF.Max(Demand, Goal);"),
 ("R1-M5 but sous la demande permis", TF, "Goal = MathF.Max(Demand, MathF.Min(Goal, Scale));", "Goal = MathF.Min(Goal, Scale);"),
 ("R1-M6 but ramené à la demande (hystérésis perdue)", TF, "Goal = MathF.Max(Demand, MathF.Min(Goal, Scale));", "Goal = Demand;"),
 ("R1-M7 bride appliquée même au-delà de la bande", TF, "if (_threats.Count == 0 || Demand <= 1f || Demand > Goal || Demand < Goal - band) Goal = Demand;\n", "if (_threats.Count == 0 || Demand <= 1f || Demand > Goal) Goal = Demand;\n"),
 ("R1-M8 maintien pris à l'échelle visée au lieu de l'échelle atteinte", TF, "held.HeldScale = Scale;", "held.HeldScale = Goal;"),
]
only = sys.argv[1:] 
out=[]
for name, path, old, new in M:
    if only and not any(name.startswith(o) for o in only): continue
    p=os.path.join(ROOT,path); src=open(p).read()
    if src.count(old)!=1:
        out.append(f"{name}\tNON APPLIQUÉE ({src.count(old)} occurrences)"); print(out[-1], flush=True); continue
    open(p,'w').write(src.replace(old,new))
    try:
        b=subprocess.run("dotnet build tests/TopDown.Tests -c Release 2>&1 | tail -3",shell=True,cwd=ROOT,capture_output=True,text=True)
        if " 0 Error" not in b.stdout:
            res="tuée (compilation)"
        else:
            t=subprocess.run('dotnet test tests/TopDown.Tests -c Release --no-build --filter "FullyQualifiedName~Action02" 2>&1',shell=True,cwd=ROOT,capture_output=True,text=True).stdout
            failed=[l.strip().split()[1] for l in t.splitlines() if l.strip().startswith("Failed TopDown")]
            res = f"TUÉE par {len(failed)} test(s): " + ", ".join(sorted(set(f.split('.')[-1].split('(')[0] for f in failed))[:4]) if failed else "SURVIVANTE"
    finally:
        open(p,'w').write(src)
    out.append(f"{name}\t{res}"); print(out[-1], flush=True)
open('/tmp/mut/result.txt','a').write("\n".join(out)+"\n")
# The sources are restored after each mutation, but the last build is a mutated one: build again.
subprocess.run("dotnet build TopDown.slnx -c Release 2>&1 | tail -2", shell=True, cwd=ROOT)
