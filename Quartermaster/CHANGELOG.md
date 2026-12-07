# Quartermaster changelog

## 0.1.0

- First version. "Keep Stocked" and "Stop Stocking" on containers; loose items of a listed kind are hauled to the container by crew on the Haul duty; kept-stocked containers no longer take overflow from haul zones.
- A kept-stocked container shows a "Keeps stocked" row in the item info panel; point at it for the list.
- Crew combine trips: several nearby loose items are collected before going to the containers.
- Jobs go only to crew who have a free hand or pocket for the item. Before, someone with full hands would walk to the item and back for ever.
- Space in a container is reserved for items on their way to it, and checked for a real free place, so a full container gets no more jobs.
- Crew no longer end up with pockets full of fetched items: with no room anywhere, they put them down.
- New "Put Away" action on a kept-stocked container.
- Restocking jobs and crew part-way through one now survive saving and loading. Before, the game dropped them on load.

- A part in a kept-stocked container that still carried the game's "belongs to a repair job" mark has it removed, so repairs can find it again.
