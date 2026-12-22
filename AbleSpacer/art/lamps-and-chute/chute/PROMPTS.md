# Rubbish chute image generation

Built-in ChatGPT image generation, with transparency enabled on every call. Stock and mod references were enlarged 16× with nearest-neighbour sampling. Generated inputs were supplied at original size. The final exports use chute.png, damage-wide.png, packing.png, normal.png and wide-normal.png. The other two originals record the first damage pass.

## chute.png

Inputs in order — ItmStorageBin2x101.png, ItmAsToolRack01.png, ItmAsEvaLocker01.png

Use case: stylized-concept. Create one original large pixel art game sprite on transparent background. Attached images are zoomed visual references only: the white wall bin for top-down camera, shape and scale, the dark tool rack and locker for simple materials and palette. Invent a different fitting. A heavy industrial RUBBISH DISPOSAL CHUTE set into a horizontal spaceship bulkhead. Top-down orthographic, far edge straight across top against wall, room towards bottom. A long low rectangular silhouette 30 chunky pixels across by only 13 chunky pixels deep, two small hinge lugs up top, corners stepped. A deep dark OPEN throat to throw trash into, a broad half-open plain scuffed grey-green steel hinged flap angled down into the throat from the top, thick charcoal rubber gasket, stout steel side cheeks funnel down to projecting hopper lip across bottom. Center of lip features a short band of only THREE bold industrial yellow and charcoal diagonal hazard stripes. One unmistakable stout lever with a faded orange-red grip on the right side. Late 1970s utilitarian steel, dirty but intact. Upper left light, medium grey highlights and dark desaturated green-grey shading. Big clean square pixel clusters, huge pixels as in references, minimal detail, broad flat tones, quiet surfaces. No fine grain, no thin lines, no black outlines, no text or icons, no grate, no slats, no contents, no crate, no scene or cast shadow. Landscape format, tightly framed with clear padding all around, one isolated object.


## damage.png

Inputs in order — chute.png, ItmStorageBin2x101Dmg02.png

Use case: precise-object-edit. Edit image 1, the garbage chute. Make a worn and damaged state for a game sprite that crossfades directly over it. Reference image 2 is just an example of the game's chunky pixel scale and damage. Lock canvas, camera, scale, palette, every contour, all mounting points and the three yellow and black diagonal stripes. Change only these local details: give the middle LEFT of the broad grey flap one big angular buckle, a torn jagged bite in its bottom edge outlined with a bright scrape and a chunky patch of rusty burnt sienna, exposing more dark opening. Tear the rubber gasket there. Bend the orange lever inward to the LEFT at an angle, keeping its base stationary. A few big scuff marks of bare metal and rust on the left side of the lower lip. Show damage in simple large pixel clusters legible at just 30 pixels across, no tiny detail or grain or debris. Keep other areas identical. Same transparent background and lighting.


## packing.png

Inputs in order — ItmStorageBin2x101Loose.png

Use case: precise-object-edit. Create just an EMPTY tan shipping frame game sprite. Image 1 shows the style and proportions of the frame around a stock bin. Remove everything inside, no bin or hardware. Draw a new plain flat light khaki tan narrow rectangular packing border, width twice its height, about one pixel thickness on a 32 x 16 pixel grid. Two diagonal reinforcing gussets in two opposite INNER corners ONLY, one at the top right and one at the bottom left, each like four large staircase steps of tan pixels. Other two inside corners square. All four outside corners square. Minimal solid single colour flat pixel art. Transparent hole, transparent outside, no shadow, detail, texture, other objects or lettering. Show the entire frame with small clear margins, horizontal landscape.


## normal.png

Inputs in order — chute.png, ItmStorageBin2x101n.png

Use case: precise-object-edit. Convert image 1, this industrial garbage chute, into a tangent space RGB NORMAL MAP for a pixel art game. Keep the exact position, size, shape, proportions, and geometry of image 1, transparent background. Image 2 shows how these normal maps should look, only a style reference. Absolutely no albedo, no shading, no lighting or shadows. Remove rust, scuffs, yellow paint, grip color and all other surface colors and details. Flat blue-violet #8080FF on all flat surfaces including deep opening. Surface normals only! Use saturated violet-purple on edges facing top, mint cyan on edges facing bottom, blue at left-facing bevels, pink at right-facing bevels. Show a broad slightly tilted flat flap, heavy raised side cheeks, hinges, raised lip with smooth continuous surface and lever on right. Flat solid color blocks, very simple big chunky pixel art steps.


## damage-normal.png

Inputs in order — normal.png, damage.png, ItmStorageBin2x101Dmg02n.png

Use case: precise-object-edit. Edit image 1, a tangent space RGB normal map, to register with the DAMAGED version in image 2. Image 3 is a style reference for pixel normal maps. Keep exact canvas, position, scale, transparency, shape and all flat blue-violet, purple, blue, pink, cyan normal colors of image 1. Change ONLY two small sections to follow image 2 exactly. 1. The left third of the flap is buckled to a creased peak and its bottom edge has a jagged triangular bite taken out, move the cyan edge up there. 2. The handle lever on the far right now leans LEFT, base stays fixed. Purple top edges, mint bottom edges, blue left bevels, pink right bevels, #8080FF flat surfaces. No albedo, no rust colors or surface detail, no shading. Keep all other pixels untouched.


## damage-wide.png

Inputs in order — damage.png, ItmStorageBin2x101Dmg02.png

Use case: precise-object-edit. Edit image 1, the already damaged chute. The very small game sprite needs MORE VISIBLE DAMAGE to its left side like the scale of destruction in image 2, the stock bin. Keep all else perfectly fixed, same size, canvas, outer perimeter, angle, transparency and pixel grid. Change ONLY the left third of the chute. Enlarge the torn bite in the left of the grey flap into a GREAT BIG jagged triangular hole exposing pitch dark interior all the way up to near the top rubber seal. Bend down a big twisted broken tab of steel beside it, bright silver scraped edge and thick burnt orange rust. Tear loose a chunky piece of rubber gasket on the left. Add a larger area of warm oxide rust and one bright scrape to the lower left lip. Work in big bold pixel-art clusters, very few colors, zero noise or grit. Leave the rest exactly the same, including the bent orange lever, three yellow stripes and both hinges. No loose debris or text. Transparent background.


## wide-normal.png

Inputs in order — damage-normal.png, damage-wide.png, ItmStorageBin2x101Dmg02n.png

Use case: precise-object-edit. Edit image 1, the RGB tangent space normal map, to match the larger damage on the left in image 2. Image 3 is style reference. Keep exact dimensions, outline, camera position, transparency, colours of image 1. The left end of the flap is now torn OFF at the left hinge, with a jagged silver edge going diagonally down from left hinge to the right, ending in a dangling bent triangular point over the opening. Adjust the mint bevel to follow this torn flap edge in image 2. Broken gasket on left. Show twist with simple planes and fat bevels, mint cyan lower edges, purple top edges, pink right-facing and blue left-facing edges. #8080FF flat surfaces. Keep right half of image 1, lever, hinges and lower lip identical. No albedo, no rust or paint marks, no shadows. Transparent background.

