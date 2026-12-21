# Tool rack pictures

Drawn to [TOOL-RACK-BRIEF.md](../TOOL-RACK-BRIEF.md). The author's pick is the cupboard: its eight files (`ItmAsToolRack01*.png`) are in `AbleSpacer/res/`, built into the DLL since Able Spacer 0.11.18, when the tool rack was built. The tie-down board, not chosen, is kept here in `alt-tiedown/` for reference; it is not built in.

Where they depart from the brief, following the stock Bulkhead Bin 3x: no light or glints painted into the colour pictures (the normal maps carry the relief); the cupboard reaches 12 rows over the floor where the bin reaches 7; loose pictures use the stock tan packing frame; normal maps use the stock convention (flat is 127, 127, 255; green rises on surfaces facing down the picture). The spanner and torque wrench have no stock sprite and are drawn in the stock chrome greys. Not tried in the game.

Since Able Spacer 0.11.20 the game draws the tools actually on a fitted rack's board onto its picture, so the fitted pictures need an empty board: brief [TOOL-RACK-BOARD-BRIEF.md](../TOOL-RACK-BOARD-BRIEF.md) (the same cupboard, board emptied and its six places marked, a top shelf, new normal maps). Until those are in `res/`, the painted cupboard stays and nothing is drawn over it: the mod knows these painted pictures, and the tie-down ones here, by their MD5 (`ToolBoard.Painted`), and treats any other fitted picture as an empty board.
