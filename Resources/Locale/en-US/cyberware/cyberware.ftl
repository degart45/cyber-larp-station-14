# Cyberware

alerts-cyberware-load-name = Neural load
alerts-cyberware-load-desc = Total neural load of your installed cyberware. Click to open diagnostics.

cyberware-status-title = Cyberware Diagnostics
cyberware-status-load = NEURAL LOAD
cyberware-status-hint = Click the body icon in the status bar to open this window.

cyberware-card-empty = NOT INSTALLED
cyberware-card-details = { $quality } · { $load }% · { $tier }

cyberware-zone-eyes = FRONTAL LOBE / EYES
cyberware-zone-operating-system = OPERATING SYSTEM
cyberware-zone-circulatory = CIRCULATORY / IMMUNE
cyberware-zone-nervous-system = NERVOUS SYSTEM
cyberware-zone-skeleton-skin = SKELETON / SKIN
cyberware-zone-arms = ARMS / HANDS
cyberware-zone-legs = LEGS

cyberware-quality-poor = Poor
cyberware-quality-standard = Standard
cyberware-quality-high = High

cyberware-tier-civilian = CIV
cyberware-tier-military = MIL

cyberware-console-title = Ripperdoc Terminal
cyberware-console-load = NEURAL LOAD
cyberware-console-patient = PATIENT: { $name }
cyberware-console-no-patient-ui = NO PATIENT ON THE TABLE
cyberware-console-patient-slots = PATIENT SLOTS
cyberware-console-source-slot = Device slot
cyberware-console-source-hand = Hand
cyberware-console-install = Install
cyberware-console-extract = Extract
cyberware-console-eject-slot = Eject chip from slot
cyberware-console-implant = { $name } · { $quality } · { $load }%
cyberware-console-implant-none = No implant selected
cyberware-console-forecast = Forecast: { $current } → { $forecast } / { $max }%
cyberware-console-skillcheck = Surgical skill check active: keep the needle inside the green arc with SPACE. Escape aborts the procedure.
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
