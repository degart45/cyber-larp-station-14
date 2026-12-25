# Cyberware

alerts-cyberware-load-name = Neural load
alerts-cyberware-load-desc = Total neural load of your installed cyberware. Click to open diagnostics.

cyberware-status-title = Cyberware Diagnostics
cyberware-status-load = NEURAL LOAD
cyberware-status-hint = Click the body icon in the status bar to open this window.
cyberware-status-body = OPERATOR BODY
cyberware-status-state = STATUS
cyberware-status-load-detail = BASE { $base }% · TEMP +{ $temp }% · LIMIT { $limit }%
cyberware-status-count = IMPLANTS: { $installed } / { $total }
cyberware-status-slot-counter = { $used } / { $total }
cyberware-status-slot-free = SLOT FREE
cyberware-status-infected = BLACKWALL INFECTED · +8% LOAD
cyberware-status-core-chip = BLACKWALL CORE CHIP
cyberware-status-biopump = BIOPUMP · CAPSULES
cyberware-status-load-normal = NORMAL
cyberware-status-load-high = HIGH
cyberware-status-load-critical = CRITICAL
cyberware-status-status-stable = LINK: STABLE
cyberware-status-status-overload = OVERLOAD: STAGE { $stage }
cyberware-status-status-psycho = CYBERPSYCHOSIS: ACTIVE
cyberware-status-status-locked = ABILITIES LOCKED
cyberware-status-status-carrier = BLACKWALL CARRIER
cyberware-status-status-infected = BLACKWALL INFECTION: ACTIVE
cyberware-status-status-takeover = BODY UNDER BLACKWALL CONTROL

cyberware-card-empty = NOT INSTALLED
cyberware-card-details = { $quality } · { $load }% · { $tier }

cyberware-zone-eyes = FRONTAL LOBE / EYES
cyberware-zone-operating-system = OPERATING SYSTEM
cyberware-zone-circulatory = CIRCULATORY / IMMUNE
cyberware-zone-nervous-system = NERVOUS SYSTEM
cyberware-zone-skeleton-skin = SKELETON / SKIN
cyberware-zone-arms = ARMS / HANDS
cyberware-zone-legs = LEGS
cyberware-zone-head = HEAD / NEURAL PORT

cyberware-quality-poor = Poor
cyberware-quality-standard = Standard
cyberware-quality-high = High

cyberware-implant-examine-quality = Chip quality: { $quality }

cyberware-tier-civilian = CIV
cyberware-tier-military = MIL

cyberware-console-title = Ripperdoc Terminal
cyberware-console-operation = OPERATION
cyberware-console-load = NEURAL LOAD
cyberware-console-patient = PATIENT: { $name }
cyberware-console-no-patient-ui = NO PATIENT ON THE TABLE
cyberware-console-patient-slots = PATIENT SLOTS
cyberware-console-source-slot = Device slot
cyberware-console-install = Install
cyberware-console-extract = Extract
cyberware-console-eject-slot = Eject chip from slot
cyberware-console-implant = { $name } · { $quality } · { $load }%
cyberware-console-implant-none = No implant selected
cyberware-console-forecast = Forecast: { $current } → { $forecast } / { $max }%
cyberware-console-emagged = Access lock bypassed.

cyberware-console-no-patient = No patient on the table.
cyberware-console-no-implant = No implant selected.
cyberware-console-no-implant-zone = That body zone has no implant.
cyberware-console-wrong-implant = This device cannot handle that implant.
cyberware-console-installed = Implant installed.
cyberware-console-extracted = Implant extracted.
cyberware-console-slot-empty = The device slot is empty.
cyberware-console-busy = The device is busy with another procedure.
cyberware-console-operation-cancelled = OPERATION ABORTED: the patient is hurt.
cyberware-console-access-denied = Access denied.

cyberware-reason-no-container = The patient cannot take cyberware.
cyberware-reason-no-implant = That is not a cyberimplant.
cyberware-reason-zone-occupied = That body zone already has an implant.

cyberware-slot-implant = cyberimplant

ent-CyberImplantBikeHorn = acoustic klaxon implant
    .desc = A civilian sound emitter for the arm slot. Honks with the sound of a bike horn and knocks down every living thing within 3 tiles - the owner too, unless the install is of high quality.

ent-ActionCyberwareHorn = Acoustic klaxon
    .desc = Emit a deafening honk that knocks down everyone within 3 tiles.


ent-CyberImplantSandevistanRnd = Sandevistan Mk.I (R&D)
    .desc = An R&D military chip for the operating system slot. It speeds the wearer's reflexes for 4.5 seconds, locally slows the surroundings within 10 tiles and drags bullets down with it. The integration grows into the spine, so the chip can only be pulled out of a dead patient.
ent-CyberImplantSandevistanSyndicate = Sandevistan "Falcon" (Syndicate)
    .desc = A Syndicate military chip for the operating system slot. It speeds the wearer's reflexes for 5.5 seconds, locally slows the surroundings within 10 tiles and drags bullets down with it. Every run burns the nervous system: when it stops, the wearer takes 8 poison and cellular damage unless neuropozyne is in the blood. Extracted only post-mortem.
ent-CyberImplantSandevistanCentcom = Sandevistan "Warp Dancer" (CentComm)
    .desc = A military chip for the operating system slot, built for CentComm. It speeds the wearer's reflexes for 6.5 seconds, almost freezes the surroundings within 10 tiles and hangs bullets in the air. The integration grows into the spine, so the chip can only be pulled out of a dead patient.
ent-NeuropozyneMedipen = Neuropozyne auto-injector
    .desc = A single-dose auto-injector of neuropozyne. It clears toxins and stops implant rejection for five minutes. A second dose is an overdose.
reagent-name-neuropozyne = neuropozyne
reagent-desc-neuropozyne = An immunosuppressant for cybernetic bodies. It suppresses implant rejection and clears toxins, but more than 15u in the blood turns into poison.
ent-ActionCyberwareSandevistan = Sandevistan
    .desc = Accelerate your reflexes and slow everything around you for a few seconds.
cyberware-sandevistan-extract-alive = CRITICAL SPINE INTEGRATION: EXTRACTION IS ONLY POSSIBLE POST-MORTEM

ent-CyberImplantMantisBlades = Mantis Blades
    .desc = A military arm implant with two high frequency blades hidden in the forearms. The blades cut through flesh and armour and are fast enough to parry the world.
ent-MantisBladeWeapon = mantis blade
    .desc = A high frequency blade extended from a cybernetic forearm.
ent-ActionToggleMantisBlades = Mantis Blades
    .desc = Extend or retract the blades hidden in your forearms.

cyberware-mantis-blades-no-hands = The implant needs hands to extend the blades.
cyberware-mantis-blades-failed = There is no free hand for the blade.
cyberware-mantis-blades-poor-cut = The badly seated blade cuts your own arm!

ent-CyberImplantSubdermalArmor = Subdermal Armor
    .desc = A civilian weave of composite plates under the skin. It slows the wearer a little, softens blunt, slash, piercing and burn damage and closes bleeding wounds without healing them.
ent-CyberImplantReinforcedTendons = Reinforced Leg Tendons
    .desc = A civilian implant for the legs. It shortens stuns and knockdowns and lets the wearer leap forward on the action button.
ent-ActionCyberLeap = Cyber Leap
    .desc = Leap forward on reinforced leg tendons.
ent-CyberImplantReflexDodger = Reflex Dodger
    .desc = A military implant in the nervous system. It makes a short dash toward the cursor and leaves blue silhouettes.
ent-CyberImplantBallisticCorrector = Ballistic Corrector
    .desc = A military implant in the eyes. It draws bullet trajectories and protects the eyes from flashes if the install is not poor.
ent-CyberImplantBiopump = Biopump
    .desc = A civilian implant in the bloodstream with isolated capsules. It injects a capsule on heavy injury.
ent-CyberImplantKerenzikov = Kerenzikov
    .desc = A military implant in the nervous system. It speeds the body up for a few seconds without slowing the surroundings.

ent-CyberwareReworkStation = implant rework station
    .desc = A dark graphite soldering station with a cyan and orange indicator, built into a machine frame. Insert an implant chip and sheets of steel, glass, silver, gold or solid plasma, then start the rework. The success chance depends on the tier: on failure materials are spent and the chip quality stays the same.

cyberware-rework-title = REWORK STATION
cyberware-rework-header = IMPLANT REWORK // TERMINAL
cyberware-rework-status-ready = READY
cyberware-rework-status-working = SOLDERING...
cyberware-rework-stock-title = RESOURCE STORAGE
cyberware-rework-stock-empty = NO RESOURCES
cyberware-rework-eject-all = ALL
cyberware-rework-eject-tooltip = Eject { $amount } pcs.
cyberware-rework-upgrade-title = REWORK
cyberware-rework-chip = CHIP: { $name }
cyberware-rework-no-chip = NO CHIP INSERTED
cyberware-rework-quality = QUALITY: { $quality }
cyberware-rework-next-level = NEXT LEVEL
cyberware-rework-level-line = { $from } → { $to }
cyberware-rework-cost-title = REQUIRED
cyberware-rework-cost-line = { $material }: { $have } / { $need }
cyberware-rework-chance = SUCCESS CHANCE
cyberware-rework-chance-value = { $chance }%
cyberware-rework-upgrade-button = START REWORK
cyberware-rework-eject-chip = EJECT CHIP
cyberware-rework-hint = Resources can be ejected 1, 5 or all at once.
cyberware-rework-verb-upgrade = Upgrade implant
cyberware-rework-verb-eject = Eject chip
cyberware-rework-busy = The station is already working.
cyberware-rework-slot-occupied = The slot already holds a chip.
cyberware-rework-max = The module is upgraded to maximum.
cyberware-rework-no-materials = Not enough materials: need { $cost }.
cyberware-rework-cancelled = Rework interrupted.
cyberware-rework-upgraded = Implant upgraded. New quality: { $quality }.
cyberware-rework-failed = Rework failed. Materials are spent and the quality is unchanged.
cyberware-rework-eject-busy = Resources cannot be ejected while the station is working.
cyberware-rework-examine-stock = Stored materials (sheets): steel { $steel }, glass { $glass }, silver { $silver }, gold { $gold }, solid plasma { $plasma }.
cyberware-rework-examine-no-chip = No chip inserted.
cyberware-rework-examine-chip = Inserted chip: quality { $quality }.
cyberware-rework-examine-cost = Next upgrade ({ $from } → { $to }): { $cost }. Success chance: { $chance }%.
cyberware-rework-material-steel = steel { $amount }
cyberware-rework-material-glass = glass { $amount }
cyberware-rework-material-silver = silver { $amount }
cyberware-rework-material-gold = gold { $amount }
cyberware-rework-material-plasma = solid plasma { $amount }

ent-SyndicateMiniRipperdoc = mini ripperdoc
    .desc = A portable one-use ripperdoc of Syndicate make. It needs no access, but it only works while a wrench bolts it to the floor, and it burns out into scrap after one procedure.

cyberware-disposable-ripperdoc-anchor-required = Bolt the terminal to the floor with a wrench first.
cyberware-disposable-ripperdoc-burned-out = THE ONE-USE SYNDICATE RIPPERDOC BURNS OUT AND CRUMBLES TO SCRAP!

cyberware-reflex-dodge-evaded = The attack missed during the reflex dodge i-frames.

cyberware-biopump-slots = Biopump slots
cyberware-biopump-slot = Slot { $index }
cyberware-biopump-slot-empty = empty
cyberware-biopump-slot-filled = { $volume }u
cyberware-biopump-slot-insert = Insert
cyberware-biopump-slot-extract = Extract
cyberware-biopump-no-item = No drug in hand.
