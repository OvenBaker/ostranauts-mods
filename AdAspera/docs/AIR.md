# Real air: where the figures come from

These figures are used when `RealHeights` is on. With it off, the standard, the air is the game's own table made smooth: the game's pressure at each of its heights, falling by a constant factor per km between them, and thinning to at most 1e-5 kg/m3 at the game's top. Rotor efficiency is then the pressure over 100 kPa to the power 0.7.

`Torch/AirModel.cs` holds one table per body: height, pressure, temperature, density. Between rows pressure and density fall by a constant factor per km; temperature goes in a straight line.

| Body | Source | Estimated rows |
|---|---|---|
| Venus | Pioneer Venus sounder probe (Seiff 1980), [NMSU](https://atmos.nmsu.edu/planetary_datasets/venus_temppres.html), 0-110 km | 150 and 190 km |
| Earth | [US Standard Atmosphere 1976](https://www.pdas.com/bigtables.html) | none |
| Mars | Viking 1 entry (Seiff and Kirk 1977), [NMSU](https://atmos.nmsu.edu/planetary_datasets/mars_temppres.html); one summer afternoon | surface temperature |
| Jupiter | Voyager (Lindal 1981), [NMSU](https://atmos.nmsu.edu/planetary_datasets/jupiter_temppres.html); Galileo probe below 1 bar | 850 km; densities worked out from pressure and temperature |
| Saturn | Voyager (Lindal 1985), [NMSU](https://atmos.nmsu.edu/planetary_datasets/saturn_temppres.html); Cassini for the top | -200 km |
| Uranus | Voyager (Lindal 1987), [NMSU](https://atmos.nmsu.edu/planetary_datasets/uranus_temppres.html) | -200 and 1,250 km |
| Neptune | Voyager (Lindal 1990), [NMSU](https://atmos.nmsu.edu/planetary_datasets/neptune_temppres.html); heights worked out | -150 and 1,000 km |
| Titan | Huygens at the ground and 250 km, Voyager (Lindal 1983, [NMSU](https://atmos.nmsu.edu/planetary_datasets/titan_temppres.html)) between, Cassini at 955 km | 500 and 1,400 km |

Heights for the giants are from the 1 bar level, which the game puts 150 km (Jupiter) or 200 km above its "surface". Real upper air changes several-fold with the sun's activity, the season and the time of day; this does not.

**The gas mix is still the game's.** It fills Jupiter and Saturn with ammonia and Uranus and Neptune with methane; really all four are mostly hydrogen and helium. The pressure and density are the real ones, so drag is right, but what a ship takes in there is not.

**Rotors.** The game's lift is pressure over 100 kPa. In real air that stops rotor ships about 70 km above Venus, against about 190 in the game's air. `RotorThinAir` raises the figure to a power below 100 kPa, as if the rotors span faster in thinner air: a game allowance, not physics. At 0.3 the ceilings over Venus are about 97 km (Squall), 110 (Sundancer) and 77 (a Squall with 20 t aboard). It also lets rotors work on Mars, where the game's rule gives most ships too little lift.

**Stations.** Checked by `tools/orbit-tests.sh air`: the lowest any orbiting station comes is 448 km (VORB, over Venus, whose air first counts at 139 km).
