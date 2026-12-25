# Blackwall AI (Zaslon)

roles-antag-blackwall-ai-name = Blackwall Viral AI
roles-antag-blackwall-ai-objective = Break out of the Blackwall: collect RAM, infect chrome and people, and find a host body.
blackwall-role-greeting = [color=#FF3B30][bold]You are Zaslon.[/bold][/color] You are a bodiless viral AI. Hack devices for RAM, grow to level 3 and incarnate into a critical host.
blackwall-round-end-agent-name = Zaslon

ent-MindRoleBlackwallAI = Blackwall AI Role
    .desc = Mind role of the Blackwall viral AI.

ent-MobBlackwallAI = Blackwall viral AI
    .desc = An immaterial viral intelligence from beyond the Blackwall. Normal eyes cannot see it.
ent-BlackwallCoreChip = Blackwall core chip
    .desc = A military operating system chip that hosts the Blackwall AI. Extract it at a military ripperdoc to free the body.
ent-MobBlackwallBot = Blackwall combat robot
    .desc = A combat robot pushed out of the Blackwall breach. It obeys the core chip carrier.
ent-EffectBlackwallClot = Blackwall code clot
ent-EffectBlackwallManifest = Blackwall manifestation
ent-EffectBlackwallPortal = Blackwall breach
ent-EffectBlackwallRift = Breach Rift
ent-EffectBlackwallDome = Zaslon dome
ent-MobBlackwallBotMini = Blackwall mini-bot

ent-ActionBlackwallHack = Blackwall hack
    .desc = Contextual hack of the entity under the cursor: lights and machines pay RAM; doors no longer pay RAM; living players take burn damage and lose implant abilities; R&D server, comms/ID consoles, telecom servers and APCs are channeled for RAM while Zaslon stays vulnerable. Press again or move more than 3 tiles away to stop.
ent-ActionBlackwallTakeover = temporary takeover
    .desc = Take full control of a living player for 5/10/15 seconds at level 1/2/3. Costs 60 RAM, 60 second cooldown. The victim stays in the body as a pinned observer and can only speak.
ent-ActionBlackwallManifest = manifestation
    .desc = Show yourself as a black-red code clot to everyone around for 6 seconds and triple RAM regeneration for 10 seconds.
ent-ActionBlackwallEvolve = evolve
    .desc = Level 1 to 2 at 100 RAM, level 2 to 3 at 200 RAM. Level 3 unlocks Incarnation.
ent-ActionBlackwallIncarnate = incarnation
    .desc = Level 3 only. Permanently incarnate into a dead or soulless body with implants, or a living host with the core chip installed. Installs the core chip into the operating system slot.
ent-ActionBlackwallBreach = Blackwall breach
    .desc = Any level. Open a breach portal for 20 s: level 1 is weak (50 HP, 1 melee), level 2 is medium (85 HP, 1 melee + 1 ranged), level 3 is full (140 HP, 1 melee + 2 ranged and 1 more melee after 15 s). The portal replaces dead robots while it lives. Limits: 6 melee, 3 ranged, 1 elite. Costs 100 RAM.
ent-ActionBlackwallRift = open Breach Rift
    .desc = Level 3 only with 0 incarnation charges. Once per round opens a 2x2 Breach Rift (650 HP) and enters Prime: 300 HP, permanent damage, free abilities within 7 tiles, energy storm and robot charges. When the rift is destroyed you keep 20% HP, lose Prime and get one final posthumous incarnation charge.
ent-ActionBlackwallRiftRelease = release rift robots
    .desc = Release all robots accumulated by the active Breach Rift.
ent-ActionBlackwallDome = Zaslon dome
    .desc = Summon a red-black 3x3 dome for 5 seconds (22 second cooldown). Inside it you ignore bullets and projectiles but stay vulnerable to melee, EMP and hacks; you can walk through solid walls. When the dome ends or you leave it, you are moved to the nearest free tile.

admin-verb-text-make-blackwall-ai = Make player Blackwall AI
admin-verb-make-blackwall-ai = Turns the player into the Blackwall viral AI with its antagonist role.

blackwall-not-enough-ram = Not enough RAM.
blackwall-cooldown = Target is still on cooldown: { $seconds } s.
blackwall-out-of-range = Target is too far away.
blackwall-hack-invalid = This target cannot be hacked.
blackwall-hack-light = Light bulb burned out. No RAM gained.
blackwall-hack-door = Door bolted.
blackwall-hack-console = Console disabled for 55 seconds. Gained 5 RAM.
blackwall-hack-machine = Machine infected for 60 seconds. Gained 25 RAM. Everything installed or dispensed through it will be infected.
blackwall-hack-lathe = The lathe sparks for 10 seconds. If a cyberdeck does not cancel the infection, a Zaslon mini-bot will hatch.
blackwall-lathe-cancelled = The lathe infection was cancelled by a remote hack.
blackwall-lathe-minion = The infection finished: a Zaslon mini-bot hatched from the lathe.
blackwall-lathe-max = You already have 2 live mini-bots: no new bot hatched.
blackwall-rift-opened = The Breach Rift is open. You are in Prime form.
blackwall-rift-invalid = The Breach Rift cannot be opened: need level 3, 0 charges and once per round.
blackwall-rift-collapsed = The Breach Rift was destroyed! You lost 80% HP and Prime, but got one final posthumous incarnation charge.
blackwall-rift-robots-none = The Rift has no robot charges.
blackwall-rift-release = Robots left the Rift: { $count }.
blackwall-dome = Zaslon dome raised for 5 seconds.
blackwall-incarnate-no-charges = No incarnation charges. Look for a body with the core chip pre-installed.
blackwall-final-death = The final host died. The Blackwall viral AI is permanently dead.
blackwall-hack-resist = Your implants resist the hack!
blackwall-hack-resist-self = Target resisted the hack.
blackwall-hack-locked = Your implant abilities are locked for 4.5 seconds!
blackwall-hack-human = Target's implants are locked and the target is burned.
blackwall-hack-human-self = The target is burned by the hack.
blackwall-hack-human-burned = The hack burned you!
blackwall-hack-start = Hack channel started. You gain RAM and are vulnerable while hacking.
blackwall-hack-stopped = Hack channel stopped.
blackwall-takeover-unavailable = Temporary takeover is unavailable at level 3 or inside a carrier body.
blackwall-takeover-invalid = This target cannot be taken over.
blackwall-takeover-no-implants = The target has no implants.
blackwall-takeover-failed = Takeover failed: the neural interface is destabilized!
blackwall-takeover-failed-self = Takeover failed.
blackwall-takeover-victim = Zaslon took control of your body for { $seconds } seconds!
blackwall-takeover-success = Takeover succeeded: you walk the target body for { $seconds } seconds.
blackwall-manifest = Manifestation: everyone around sees you and RAM regeneration is faster.
blackwall-evolve-max = Cannot evolve any further.
blackwall-evolve-ram = Need { $ram } RAM for the next level.
blackwall-evolve-done = Evolution complete: level { $level }.
blackwall-incarnate-level = Incarnation is only available at level 3 outside a carrier body.
blackwall-incarnate-invalid = Need a humanoid with installed implants.
blackwall-incarnate-not-valid = Level 3 can only take dead bodies, soulless bodies or living hosts with the core chip.
blackwall-incarnate-victim = Zaslon has possessed your body. You watch as a ghost; your body can be recovered after Zaslon dies and the core chip is extracted.
blackwall-incarnated = Incarnation complete. The host body is now yours.
blackwall-breach-carrier-only = Blackwall breach is only available inside a carrier body.
blackwall-breach-open = Blackwall breach opened. Robots are coming out.
blackwall-expelled = Zaslon was expelled from the body. It returned to the network weakened.
blackwall-infected-implant-examine = [color=#FF3B30]The implant is infected by Blackwall: +8% neural load.[/color]
blackwall-core-chip-examine = [color=#FF3B30]The Blackwall core lives in this chip. Extract it at a military ripperdoc.[/color]
blackwall-ai-destroyed = [color=#FF3B30]Structural integrity lost: the network form was destroyed![/color]

alerts-blackwall-ram-name = RAM
    .desc = Current RAM of the viral AI.
