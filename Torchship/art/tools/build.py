"""Regenerate the complete set, without reading stock art."""

import fittings
import hoses
import pumps
import tanks
from pixel import OUT

if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    tanks.draw()
    fittings.draw()
    pumps.draw()
    hoses.draw()
