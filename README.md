# VL-85 Goliath

A heavy tandem-rotor transport helicopter with two turbofans, a wide ramp, heavy sling hook and custom flight computer.

This is a test variant.

![The Goliath in flight](pictures/goliath.jpg)

- Fits between the Tarantula and the Mercator: more lift, a bigger bay and a wider ramp than the Tarantula
- Carries up to 40 tonnes, 80 tonnes in total
- Six-blade rotors that slow down at high speed
- Lifts heavy vehicles on the sling
- Four pylons and a chin gun
- Its own cockpit, laid out like the V-22 Osprey's: square screens in front of each pilot, backup dials that work, windows in the floor, and hook and landing cameras
- A large hook camera in the middle that stays on at any speed
- The screens change with speed; `]` locks them
- Landing help on the screens: which way you drift, and the key for auto hover
- Battle damage with structure inside: leaking tanks, gearboxes that lose oil

![The cockpit, drawn outside the game](pictures/cockpit_drawing.jpg)

*The cockpit. This is a drawing made outside the game, not a screenshot.*

![The cargo ramp open in flight](pictures/ramp.jpg)

![Two of the standard liveries](pictures/liveries.jpg)

![Battle damage](pictures/battle_damage.jpg)

Version 0.8.3 has been flown by two players over the internet. Most of 0.8.6 was tested with two copies of the game on one PC. The new cockpit in 0.8.8 has not been tested in flight or in multiplayer yet.

## Install

1. Install BepInEx 5.
2. Put `HeavyLift.dll` in `Nuclear Option/BepInEx/plugins/HeavyLift/`.
3. Start the game. The aircraft is listed as VL-85 Goliath.

**Multiplayer:** the host and every player need the same version of this mod, and the same other mods that add aircraft or weapons. You can leave it installed when you join servers without it; the Goliath is hidden there.

Made for game version 0.35.4.

## Build it yourself

Needs the .NET SDK, the game and BepInEx 5. If the game is not in the default Steam folder, pass its location:

```
cd src
dotnet build -c Release -p:GameDir="D:\Games\Nuclear Option"
```

`modelling/` holds the Python scripts that make the shapes, paint and sounds in `src/Assets`. They are there to show how those files were made. They measure themselves against a cockpit outline read from your own copy of the game, which is not included, so they do not run as they are.

This mod was made with AI assistance.

## Game files

No game models, textures or sounds are included. While the game runs, the mod reuses parts of the Tarantula and the UH-90 from the player's own installed copy. The nose was shaped to fit around the Tarantula's cockpit.

Not affiliated with Shockfront Studios.

## Licence

MIT, see [LICENSE](LICENSE).
