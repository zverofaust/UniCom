using UnityEngine;

namespace UniCom.Prototype
{
    // One universal answer to "how does this NPC regard the player?" (owner, 2026-12-06).
    //   Neutral    indifferent to the player.
    //   Hostile    may be fired on openly, but is not targeting the player.
    //   Aggressive targets the player, in line with its combat protocol (a civilian's is to flee).
    // Firing on any NPC makes it Aggressive. It returns to Hostile or Neutral only if it surrenders.
    // Events and encounters set the underlying flags as before; everything that needs the answer asks here.
    public sealed partial class SpaceMovementPrototype
    {
        private enum NpcStance { Neutral, Hostile, Aggressive }

        private NpcStance StanceOf(WorldTraffic.Npc n)
        {
            if(n==null)return NpcStance.Neutral;
            // A ship that has surrendered stands down, and must be provoked again.
            if(n.HailRestrained)
            {
                n.AggressiveToPlayer=n.ProvokedByPlayer=false;
                return NpcHostileByNature(n)?NpcStance.Hostile:NpcStance.Neutral;
            }
            // Once it has turned on the player it stays Aggressive, whatever it is doing at the moment:
            // changing target, losing sight or being out of range does not make it ignore the player.
            if(NpcTargetsPlayer(n))n.AggressiveToPlayer=true;
            if(n.AggressiveToPlayer)return NpcStance.Aggressive;
            return NpcHostileByNature(n)||NpcEngagedByPlayer(n)?NpcStance.Hostile:NpcStance.Neutral;
        }

        // Combat uses this to decide who may fire on the player. Raiders and trap ships qualify only
        // once they turn on the player; any other ship once the player has fired on it.
        private bool NpcTargetsPlayer(WorldTraffic.Npc n)=>
            n.EventParticipant?n.RaidRetaliates:NpcEngagedByPlayer(n);

        private bool NpcEngagedByPlayer(WorldTraffic.Npc n)=>
            engagedNpcs.Contains(n)||n.TestAggressive||n.ModuleHostile;

        // Outlaws and raiders are hostile before they ever act on the player.
        private bool NpcHostileByNature(WorldTraffic.Npc n)=>
            n.EventOutlaw||!n.TestEnemy&&(n.Affiliation==WorldTraffic.Npc.Allegiance.Bandit||
                n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate&&FederationStanding>-5f);

        // The player has fired on this NPC: it becomes Aggressive.
        // Returns true the first time.
        private bool ProvokeNpc(WorldTraffic.Npc n)
        {
            bool first=engagedNpcs.Add(n);
            if(n.EventParticipant)n.RaidRetaliates=true;
            n.AggressiveToPlayer=true;
            if(worldTraffic!=null)
                foreach(var ally in worldTraffic.ProvokeOutlaws(n))
                {
                    engagedNpcs.Add(ally);
                    ally.AggressiveToPlayer=true;
                    worldTraffic.Retain(ally,WorldTraffic.PersistenceReason.Attack,60);
                }
            return first;
        }
    }
}
