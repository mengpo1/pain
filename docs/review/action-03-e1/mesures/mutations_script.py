import subprocess, sys, os, re
R='/home/user/pain'
G='src/TopDown.Core/Ground/GroundSystem.cs'
A='src/TopDown.Core/World/Actor.cs'
C='src/TopDown.Core/World/Combat.cs'
B='src/TopDown.Core/Ai/EnemyBrain.cs'
W='src/TopDown.Core/World/GameWorld.cs'
P='src/TopDown.Core/Presentation/ActorPose.cs'
V='src/TopDown.Content/ContentValidator.cs'
M=[
("after a won struggle, the full get-up effort is asked again", [(G,"if (won && after > 0f)","if (false && won && after > 0f)")]),
("each member of a pair presses as hard as one attacker alone (no (1+bonus)/2)", [(G,"(1f + Settings.Duo.CollectiveBonus) / 2f","1f")]),
("the collective bonus is lost (each press of a pair weighs half)", [(G,"(1f + Settings.Duo.CollectiveBonus) / 2f","0.5f")]),
("the defender against a pair uses the position's coefficient", [(G,"            coefficient = Settings.Duo.Defender;\n","")]),
("the resistance against a pair is the leader's only", [(G,"            resistance = (resistance + Settings.ValuesOf(assistant.Definition.Id).Resistance) / 2f;\n","")]),
("the second's presses do not move the gauge", [(G,"            change += second;\n","")]),
("a holder's press shows as a parried blow", [(G,"        if (DuoOf(actor) is { } duo && duo.RoleOf(actor) == DuoRole.Holder) return;\n","")]),
("a second that joins gives no ground", [(G,"        struggle.Gauge = MathF.Min(struggle.Gauge + shift, cap);\n","")]),
("the join cap is ignored", [(G,"MathF.Min(struggle.Gauge + shift, cap)","MathF.Min(struggle.Gauge + shift, 0.99f)")]),
("a pair formed before the struggle starts from the position's start", [(G,"pair ? Settings.Duo.Start : Settings.Position(position).Start","Settings.Position(position).Start")]),
("the struggle does not follow the second that took over", [(G,"if (struggle.Defender is { State: ActorState.BeingExecuted, Executioner: { } lead } && lead != struggle.Attacker && lead == struggle.Assistant)","if (false && struggle.Defender is { State: ActorState.BeingExecuted, Executioner: { } lead } && lead != struggle.Attacker && lead == struggle.Assistant)")]),
("the leader leaving frees the victim even with a second on it", [(A,"                target.Executioner = partner;","                target.ReleaseFromExecution();")]),
("a third attacker may join (no cap of two)", [(A,"        if (leader.ExecutionPartner is not null || ExecutionPartner is not null) return false;\n",""),(G,"leader.ExecutionFinished || leader.ExecutionPartner is not null) return false;","leader.ExecutionFinished) return false;"),(G,"leader.ExecutionAnimation == ExecutionAnimation.Shoot || DuoOf(victim) is not null) return false;","leader.ExecutionAnimation == ExecutionAnimation.Shoot) return false;")]),
("pairs on any victim anatomy", [(G,"if (!duo.Anatomies.Contains(victim.Definition.Anatomy) || !duo.Anatomies.Contains(joiner.Definition.Anatomy)","if (!duo.Anatomies.Contains(joiner.Definition.Anatomy)")]),
("an armed gunman joins instead of shooting", [(G,"joiner.Weapon is { Definition.IsFirearm: true, IsEmpty: false }) return false;","joiner.Weapon is { Definition.IsFirearm: true, IsEmpty: false } && false) return false;")]),
("joining from any distance", [(G,"if (gap > Settings.Duo.JoinRange || !_world","if (!_world")]),
("joining through walls", [(G," || !_world.Physics.HasLineOfSight(joiner.Position, victim.Position, Blocking.Movement)) continue;",") continue;")]),
("places against a wall count as free", [(G,"        return _world.Physics.CanWalkStraight(victim.Position, beyond, who.Radius * 0.75f);","        return true;")]),
("the configuration key (V) is ignored", [(G,"string prefer = PreferDuoOverride ?? (duo.","string prefer = (duo.")]),
("the scene's configuration is ignored", [(G,"duo.PreferByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : duo.Prefer","duo.Prefer")]),
("the scene's struggle position is ignored", [(G,"Settings.Struggle.PreferByLevel.TryGetValue(_world.Level.Id, out string? scene) ? scene : Settings.Struggle.Prefer","Settings.Struggle.Prefer")]),
("a member pushed away from its place stays in the pair", [(G,"Vector2.Distance(member.Position, place.Position) > Settings.Duo.Leash ? member : null","(Actor?)null")]),
("no settling at the end of the step", [(W,"Ground?.Settle();","")]),
("a pair never breaks", [(G,"            if (whole) continue;","            if (whole || victim.IsAlive || !victim.IsAlive) continue;")]),
("the leader always takes the counter, even when the second holds", [(G,"duo is not null && duo.AssistantRole == DuoRole.Holder && duo.LeaderRole != DuoRole.Holder ? duo.Assistant : attacker","attacker")]),
("the other member of a pair is not shoved off", [(G,"        if (other is not null) Counter(other, defender, CounterSettings.SecondName, otherAway, struggle.Position);\n","")]),
("any anatomy kneels", [(G,"kind == CounterSettings.KneelName && counters.Kneel.Anatomies.Contains(target.Definition.Anatomy)","kind == CounterSettings.KneelName")]),
("immune characters are thrown off", [(G,"kind == CounterSettings.ProjectionName && !target.Definition.KnockdownImmune","kind == CounterSettings.ProjectionName")]),
("thrown off into a wall", [(G,"\n                && _world.Physics.CanWalkStraight(target.Position, target.Position + away * counters.Projection.Room, target.Radius * 0.8f))",")")]),
("the leg is hurt every time", [(G,"\n            && _random.NextDouble() < counters.Leg.Chance)",")")]),
("the leg is hurt in any position", [(G,"counters.Leg.Chance > 0f && counters.Leg.Positions.Contains(position) && target","counters.Leg.Chance > 0f && target")]),
("kneeling lasts as long as the second's shove", [(G,"                seconds = counters.Kneel.Seconds;","                seconds = counters.Second.Seconds;")]),
("the second's shove lasts as long as kneeling", [(G,"                seconds = counters.Second.Seconds;","                seconds = counters.Kneel.Seconds;")]),
("the countered attacker may execute again at once", [(G,"        if (!float.IsInfinity(seconds)) state.NoExecuteUntil = _world.Time + seconds + Settings.Struggle.RetryDelay;\n","")]),
("the projection knocks out for the thrown object's time", [(G,"                _forcedFall = seconds;\n","")]),
("counters apply even when switched off", [(G,"Settings.Counters.Enabled ? ChooseCounter(primary, primaryPosition, primaryAway) : CounterSettings.PushName","ChooseCounter(primary, primaryPosition, primaryAway)")]),
("a spent AI second never lets go", [(G,"if (assistant is { IsPlayer: false } && StateOf(assistant).Endurance < giveUp)","if (assistant is { IsPlayer: false } && StateOf(assistant).Endurance < giveUp && false)")]),
("one of a pair letting go frees the victim", [(G,"bool alone = struggle.Assistant is null;","bool alone = true;")]),
("the second strikes and finishes on its own", [(C,"            if (victim.Executioner != actor) continue;\n","")]),
("the second is dropped from the execution at once", [(C,"(victim.Executioner != actor && !actor.IsAssistingExecution)","victim.Executioner != actor")]),
("pair members take the usual execution place", [(C,"_world.Ground?.PlaceOf(actor, victim) ?? ExecutionPose","ExecutionPose")]),
("the execute key never joins", [(C,"return _world.Ground?.TryJoin(actor) == true;","return false;")]),
("the AI never joins", [(B,"if (_world.Ground is { } ground && ground.CouldJoin(_self, target))","if (_world.Ground is { } ground && ground.CouldJoin(_self, target) && false)")]),
("the AI only ever watches the player", [(B,"Target is { IsPlayer: false, IsAlive: true } other && _self.IsHostileTo(other))","Target is { IsPlayer: false, IsAlive: true } other && _self.IsHostileTo(other) && false)")]),
("mapped animations are ignored", [(P,"if (world.Ground?.PoseKeys(actor) is { Count: > 0 } keys) return pose with { Keys = [.. keys, .. pose.Keys] };","if (world.Ground?.PoseKeys(actor) is { Count: > 0 } keys) return pose;")]),
("a wrong collective bonus is accepted", [(V,"if (duo.CollectiveBonus is < -0.5f or > 1f)","if (duo.CollectiveBonus is < -50f)")]),
("a negative pressesAfterEscape is accepted", [(V,"if (ground.GetUp.PressesAfterEscape < 0f)","if (ground.GetUp.PressesAfterEscape < -100f)")]),
]
only = set(sys.argv[1:])
out = open('/tmp/mut/log.txt','a')
for i,(desc,edits) in enumerate(M,1):
    mid=f"M{i:02d}"
    if only and mid not in only: continue
    saved={}
    ok=True
    for f,old,new in edits:
        p=os.path.join(R,f)
        s=saved.get(p) or open(p).read()
        saved.setdefault(p,s)
        cur=open(p).read()
        if cur.count(old)!=1:
            ok=False; print(mid,"NOT UNIQUE",f,cur.count(old)); break
        open(p,'w').write(cur.replace(old,new))
    try:
        if not ok:
            out.write(f"{mid}  N/A  {desc}\n"); continue
        b=subprocess.run("dotnet build tests/TopDown.Tests -c Release 2>&1 | tail -3",shell=True,cwd=R,capture_output=True,text=True).stdout
        if "error" in b and "0 Error" not in b:
            out.write(f"{mid}  COMPILE  {desc}\n{b}\n"); print(mid,"compile"); continue
        t=subprocess.run("dotnet test tests/TopDown.Tests -c Release --no-build --filter 'FullyQualifiedName~Action03' 2>&1",shell=True,cwd=R,capture_output=True,text=True).stdout
        fails=sorted(set(re.findall(r"^\s+Failed (\S+)",t,re.M)))
        summ=[l for l in t.splitlines() if "Passed!" in l or "Failed!" in l]
        status="KILLED" if fails else "SURVIVED"
        out.write(f"{mid}  {status}  {desc}\n    {', '.join(sorted(set(f for f,_,_ in edits)))}\n    {summ[-1].strip() if summ else '?'}\n")
        for f in fails[:8]: out.write(f"    - {f.replace('TopDown.Tests.','')}\n")
        if len(fails)>8: out.write(f"    ... and {len(fails)-8} more\n")
        out.flush(); print(mid,status,len(fails),flush=True)
    finally:
        for p,s in saved.items(): open(p,'w').write(s)
