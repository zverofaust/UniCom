using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Colonies in cut-off systems (no Jump Bridge). They are poorer than connected ones and
    // their stations are Frontier Stations. See Design/Galaxy.md.
    public sealed partial class GalaxyChunkPrototype
    {
        // Percent chance that a suitable world is settled.
        private const uint FrontierSettlementChance=25u;
        // Out of 100 settled worlds, those below the first figure are level 1, those below
        // the second level 2, and the rest level 3.
        private const uint FrontierLevelOneBelow=60u;
        private const uint FrontierLevelTwoBelow=95u;

        private readonly HashSet<int> settledCutOffSystems=new HashSet<int>();

        // Runs after Pirate Havens are placed, so settlement cannot take the empty systems
        // they need.
        private void SettleCutOffSystems(JumpNetworkPrototype network)
        {
            var colonies=new List<Body>();
            foreach(var body in Bodies)
            {
                if(body.Kind!=BodyKind.RockyPlanet && body.Kind!=BodyKind.Moon)continue;
                int system=body.SystemIndex;
                if(system<=0 || network.Degree[system]!=0 || IsNaturallyIsolated(Stars[system].StarType) ||
                    Stars[system].PirateHavenCount>0 || !IsSettlementBiome(body.PlanetClass))continue;
                if((uint)StableArtHash(system,body.Name,101)%100u>=FrontierSettlementChance)continue;
                uint roll=(uint)StableArtHash(system,body.Name,67)%100u;
                body.ColonyLevel=roll<FrontierLevelOneBelow?1:roll<FrontierLevelTwoBelow?2:3;
                settledCutOffSystems.Add(system);
                colonies.Add(body);
            }
            NameSettledSystems();
            foreach(var colony in colonies)
            {
                CreateColonyOverlays(colony);
                PlaceColonyStation(colony,StationArchetype.FrontierStation);
            }
            Debug.Log("UniCom frontier | Settled cut-off systems: "+settledCutOffSystems.Count+
                " | Colonies: "+colonies.Count);
        }

        // Settled systems get a real name in place of "Uncharted-###".
        private void NameSettledSystems()
        {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var star in Stars)names.Add(star.Name);
            var namingRandom=new System.Random(unchecked(GalaxySeed ^ 0x46524F4E));
            var systems=new List<int>(settledCutOffSystems);
            systems.Sort();
            foreach(int system in systems)
            {
                string name;
                do name=ThreePartStarName(namingRandom);
                while(!names.Add(name));
                RenameSystem(system,name);
            }
        }
    }
}
