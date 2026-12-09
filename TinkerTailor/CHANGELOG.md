# Tinker & Tailor: changelog

## 0.3.3

- Sunlight counts. A marking the sun reaches through a window or a gap in the hull is lit like one under a lamp, and so is one reached by any other light the game is drawing, such as reflected sunlight from Ad Aspera Per Ostra.

## 0.3.2

- Whether a lamp reaches a marking is now decided by the game's own test for what blocks light. Closed doors block it, open doors and windows let it through.

## 0.3.1

- Luminous paint glows for thirty minutes, not ten. It is fully charged whenever a working lamp can see it and only fades in the dark.
- A lamp has to be in view to count, for luminous and reflective paint alike. One behind a wall does nothing.

## 0.3.0

- **Renamed Tinker & Tailor** (was Wheeler & Wilson while it was being built). Delete `WheelerWilson.dll` from `BepInEx\plugins` if you have it.
- **Paint finishes:** normal, matte, reflective and luminous. Reflective shines back at working lamps. Luminous charges in the light and glows green or yellow-green for about ten minutes after the lights go out.
- **Any colour:** mix your own with three sliders, as well as the seven ready-mixed.

## 0.2.0

- **Painting needs a stencil kit.** The Tinker & Tailor 'Signwriter' is a new hand tool, sold at station supply kiosks. The selected crew member has to carry it, it reaches three tiles' walk from them, and it is used up after 200 markings.
- Settings: `NeedKit`, `Reach`, `Uses`, and `GiveKit` for testing.

## 0.1.0

- First version: the stencil tool. Paint 67 built-in symbols, or your own PNG logos, onto floor tiles in seven colours.
