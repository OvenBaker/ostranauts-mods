# Planet views: picture briefs

Painted through Codex (ChatGPT subscription). The mod adds all light and shadow, so the pictures must be evenly lit.
References: NASA/JPL-Caltech PIA23791 (Venus, Mariner 10; public domain) for the clouds, the game's own globe for colour.
`cut.py Venus 200 178 148` makes the files in `../res`.

## Globe

Use your image generation tool to paint ONE picture and save it as venus-globe-lit.png in the current folder. Do not draw it with code. Make no other files.
It is the planet Venus for a top-down 2D spaceship game with painterly, realistic concept-art planets. The game adds the shadow itself, so this must be the planet with FULL, EVEN light: like a full moon seen with the sun directly behind the viewer. No shadow side, no terminator, no darker half, no highlight on one side. Brightness is the same left, right, top and bottom.
Attached: 1) a real spacecraft photo of Venus: use its cloud structure, a smooth veil with long soft sweeping streaks curving from the equator toward the poles. 2) the game's own globe: MATCH its colours (pale cream-grey bands, warm tan and ochre bands) and painterly finish, but NOT its shadow.
Composition: square, as large as the tool allows. One perfectly round, complete disc, exactly centred, 90% of the picture's width. Crisp soft edge, no glow, no ring. Plain pure black around it, no stars, no text.
When saved, reply with only its size in pixels.

## Low orbit

Use your image generation tool to paint ONE picture and save it as venus-low-lit.png in the current folder. Do not draw it with code. Make no other files.
It is Venus seen from low orbit, for a top-down 2D spaceship game. Attached: 1) an earlier version: keep its composition, its curved edge in exactly the same place, its viewpoint, cloud streaks and colours. 2) a real photo of Venus for the cloud structure. 3) the game's own globe, for colour.
Change ONE thing: the light. The game adds the shadow itself, so the planet must have FULL, EVEN light: brightness is the same at left, middle, right and along the edge. No shadow side, no dusk, no bright corner. The right side shows the same clear cream and tan cloud streaks as the left.
Square, as large as the tool allows. The planet runs off the top, left and right. Below its edge: plain pure black. Edge soft, no glow. No text.
When saved, reply with only its size in pixels.

## The other worlds (0.18.0)

The same two briefs, with the world's name, its photographs, the game's own globe for colour, and one line on what it looks like. For the low-orbit view `Venus-low.png` is attached for its composition only, so that every edge lies in the same place, and the finished globe for its colours. Airless worlds: clean edge, no glow. All photographs are NASA's (public domain).

| World | Photographs | Globe | Low orbit | `cut.py` |
|---|---|---|---|---|
| Mercury | PIA15162, PIA11364 | an airless rocky world: dark warm grey, densely cratered, with bright ray craters and smooth plains | cratered dark grey ground with a few bright ray craters | `100 98 96` |
| Earth | AS17-148-22727 (Apollo 17), GSFC Blue Marble | deep blue oceans, white weather systems, Africa and Arabia in view as in the Apollo photo | deep blue ocean, streets and swirls of white cloud, a stretch of tan and green coast | `136 148 150 .2` |
| Luna | PIA00405, PIA14011 | Earth's Moon: pale grey highlands, dark grey maria, bright ray craters | pale grey cratered highlands beside the edge of a dark smooth mare | `171 169 169` |
| Mars | PIA00407, PIA02653 | rust red and ochre deserts, darker brown regions, a long canyon, a few thin wisps of white cloud | rust red and ochre desert, craters, a branching canyon, darker brown sand | `158 98 80` |
| Jupiter | PIA22946, PIA04866 | cream, white and rust-brown bands with turbulent edges and one red oval storm | cream, white and rust-brown bands sweeping across, with fine swirls where they meet | `178 166 150` |
| Europa | PIA19048, PIA00502 | smooth pale ivory ice crossed by long thin reddish-brown cracks | smooth pale ivory ice crossed by long thin reddish-brown cracks and ridges | `176 162 138` |
| Ganymede | PIA00716, PIA24682 | dark brown-grey old ground broken by paler grooved bands, with bright white craters | dark brown-grey ground broken by paler grooved bands, with a few bright craters | `122 109 93` |
| Saturn and its rings | PIA11141, PIA08388 | soft pale gold, butter and tan bands, very smooth. NO RINGS and no ring shadows: the game adds the rings itself | soft pale gold, butter and tan bands, very smooth. No rings and no ring shadows | `186 164 132` |
| Titan | PIA14602, PIA06230 | a thick, almost featureless golden-orange haze, a little deeper in colour toward the edge | a thick golden-orange haze, almost featureless, with very faint broad streaks | `196 156 70` |
| Uranus | PIA18182 | pale grey-cyan, almost featureless, with very faint soft bands | pale grey-cyan haze, almost featureless, with very faint broad bands | `146 166 171` |
| Neptune | PIA01492, PIA01142 | clear blue with soft darker and lighter bands, a few thin white streaks of cloud and one faint dark oval | clear blue with soft bands and a few thin bright white streaks of cloud | `100 135 182` |
| Ceres | PIA21906, PIA19562 | a small airless world: dark neutral grey, densely cratered, perfectly round, with one tiny very bright white spot | dark neutral grey cratered ground, many craters of all sizes, one tiny bright white spot | `104 104 104` |

**Rings.** Saturn's ring system alone, seen from exactly above the pole, evenly lit all round, no planet and no shadow, plain black round it: the dark C ring, broad bright B ring, black Cassini Division, paler A ring with its Encke gap. `cut.py Saturn-rings` reads colour and thickness off it from the inside out.

## Worlds without a backdrop in the game (0.19.0)

The same briefs. There is no globe of the game's to match, so our Ganymede was attached for its finish only. NASA photographs, public domain. Others borrow these: see `PlanetScene.Bodies`.

| World | Photographs | Globe | Low orbit | `cut.py` |
|---|---|---|---|---|
| Io | PIA02308, PIA01667 | pale sulphur yellow with cream-white frost, orange and rust patches, dozens of small dark volcanic pits, one with a broad red ring round it. Muted, natural colours, not lurid | pale sulphur-yellow and cream plains, orange and rust stains, dark volcanic pits with short black lava flows | `150 150 150 0 .62` |
| Callisto | PIA03456, PIA01298 | very dark brown-grey, evenly covered with countless small bright white craters, one large pale bull's-eye of rings. Muted, natural colours | very dark brown-grey ground evenly peppered with small bright white craters | `150 150 150 0` |
| Triton | PIA00317, PIA01538 | pale pinkish-white ice in the lower part with dark wind streaks, faintly blue-grey dimpled ground like a melon's skin in the upper part | pale pinkish-white ice with dark wind streaks beside dimpled grey-tan ground like a melon's skin | `150 150 150 0` |
| Pluto | PIA20291, PIA19952 | tan and peach ground, a great smooth heart-shaped plain of cream-white ice, dark red-brown regions. Natural colours, as in the first photo | smooth cream-white ice plain meeting rugged tan mountains, dark red-brown ground beyond | `150 150 150 0 .68` |
| Vesta | PIA15678 | grey, slightly warm rock, heavily cratered, long parallel grooves round the middle. Draw it as a perfectly ROUND ball even though the real one is lumpy | grey rock, many craters, long parallel grooves | `150 150 150 0` |
| Rhea | PIA07763, PIA12648 | pale neutral grey ice, densely cratered, with a few faint white wisps | pale neutral grey ice, densely covered with craters | `150 150 150 0` |
| Iapetus | PIA08384, PIA11690 | two-toned: half bright cream-white ice, half very dark chocolate brown, meeting in a ragged, speckled border; cratered. The dark half is dark GROUND, not shadow | ragged border between bright cream-white ice and very dark chocolate-brown ground, cratered. The dark part is ground, not shadow | `150 150 150 0` |
| Dione | PIA12553, PIA07748 | pale grey ice with bright white branching ice cliffs like wisps across one side, cratered | pale grey cratered ice crossed by bright white branching ice cliffs | `150 150 150 0` |
| Tethys | PIA07738, PIA18317 | very pale, almost white ice, cratered, one enormous shallow crater and a long wide canyon | very pale, almost white cratered ice with one long wide canyon | `150 150 150 0` |
| Enceladus | PIA06254, PIA11133 | brilliant white, smooth young ice with fine cracks and ridges, and long pale blue-green fractures in the lower part | brilliant white smooth ice crossed by fine cracks and long pale blue-green fractures | `206 212 216 1` |
| Mimas | PIA12570, PIA12568 | mid grey ice, densely cratered, one huge crater a third as wide as the moon, with a peak in its middle | mid grey ice, densely covered with deep craters | `150 150 150 0` |

## Lumpy moons (0.21.0)

The globe brief, with "Its outline is IRREGULAR and lumpy, not a ball" and Ganymede for finish only. `cut.py Phobos-lump` cuts the globe and its mask (`Arrokoth-lump .552 .505`: its waist, which has to be the middle); `cut.py Phobos-low 150 150 150 0` the close-up. Moonlet is nobody in particular and serves many. NASA photographs, public domain.

| Moon | Photographs | Globe | Low orbit |
|---|---|---|---|
| Phobos | PIA10368 | potato-shaped grey-brown rock, 5 to 4, one enormous crater near one end, long parallel grooves | grey-brown cratered dusty rock with long parallel shallow grooves |
| Deimos | PIA11826 | blunt, angular lump of dull grey-tan dust, 6 to 5, small soft-edged craters, a broad shallow hollow | smooth tan-grey dust, few shallow half-buried craters, small boulders |
| Amalthea | PIA01074, PIA02532 | dull dark red, elongated, knobbly, 5 to 3, two huge shallow craters, pale greenish-grey patches on its ridges | Moonlet's |
| Arrokoth | none | two rounded lobes touching at a short bright neck, dark red-brown, mottled | Deimos's |
| Moonlet | PIA06062, PIA00119 | dark neutral-grey, chunky, angular, heavily cratered | dark neutral-grey rugged ground, heavily cratered, boulders |
