using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Torchship
{
    /// <summary>
    /// The things of one kind on each ship. Finding them searches the whole ship, tens of thousands of parts on a station, so
    /// it is done again only when Ad Aspera says one of the things we watch has been fitted, taken off, broken, switched, put
    /// down or picked up, or the ship's rooms were rebuilt (Radiators.Parts), or Drop is called. The test must only ask for marks
    /// that are in Radiators.Watched, and conditions a thing has from its making or loses by becoming another form; anything
    /// else is asked of the things on the list each time.
    /// </summary>
    internal sealed class KeptList
    {
        private sealed class Found
        {
            internal int Parts, Drops;
            internal bool Loaded;
            internal List<CondOwner> Things;
        }

        private readonly CondTrigger test;
        private readonly ConditionalWeakTable<Ship, Found> ships = new ConditionalWeakTable<Ship, Found>();
        private int drops;
        internal int Searches;          // for the tests

        internal KeptList(CondTrigger test) { this.test = test; }

        /// <summary>Those standing in the ship now: not carried, not in anything.</summary>
        internal List<CondOwner> On(Ship ship)
        {
            Found f;
            int parts = AdAspera.Radiators.Parts(ship);
            bool loaded = ship.LoadState >= Ship.Loaded.Full;
            if (!ships.TryGetValue(ship, out f) || f.Parts != parts || f.Drops != drops || f.Loaded != loaded)
            {
                f = new Found { Parts = parts, Drops = drops, Loaded = loaded, Things = ship.GetICOs1(test, false, false, false) };
                Searches++;
                ships.Remove(ship);
                ships.Add(ship, f);
            }
            List<CondOwner> here = new List<CondOwner>();
            foreach (CondOwner co in f.Things) if (co != null && !co.bDestroyed && co.ship == ship && co.objCOParent == null) here.Add(co);
            return here;
        }

        /// <summary>Tells Ad Aspera which marks the lists here go by. Once, at load.</summary>
        internal static void Watch()
        {
            HashSet<string> marks = AdAspera.Radiators.Watched;
            marks.Add(CoolantParts.AnyPart); marks.Add(PeroxideParts.AnyPart); marks.Add(SleeveParts.AnySleeve); marks.Add(FittingParts.AnyFitting); marks.Add(HoseParts.LaidMark); marks.Add(WaterTanks.Mark); marks.Add(ScoopParts.Mark); marks.Add(Deuterium.Mark);
            for (int i = 0; i < FittingModel.Stops.Length; i++) marks.Add(FittingParts.Relief(i));
        }

        /// <summary>A mark was put on or taken off something where it stands: look again, on every ship.</summary>
        internal void Drop() { drops++; }
    }
}
