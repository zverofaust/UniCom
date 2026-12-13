using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // The game's side of the pirate bases: building them from the galaxy, saving, and their part
    // of the Economy Report. Rules belong in PirateEconomy.cs. See Design/Piracy.md.
    public sealed partial class SpaceMovementPrototype
    {
        private PirateEconomy pirates;
        private GalaxyChunkPrototype piratesGalaxy;

        // Brought up to date when read. The living economy steps the bases cycle by cycle with
        // itself, so they are always read through it.
        private PirateEconomy CurrentPirates()
        {
            if(CurrentEconomy()==null)return null;
            return pirates;
        }

        private void EnsurePirates()
        {
            if(pirates==null||piratesGalaxy!=galaxy)
            {
                piratesGalaxy=galaxy;
                pirates=BuildPirates();
            }
        }

        // Lets the pirates raid this economy's cargo ships.
        private void AttachPirates(EconomySimulation target)
        {
            target.CycleStarting=now=>pirates?.AdvanceTo(now);
            target.Exposure=(from,to)=>pirates==null?1:pirates.Exposure(ColonySystem(from),ColonySystem(to));
            target.Looted=(from,to,volume)=>pirates?.TakeLoot(ColonySystem(from),ColonySystem(to),volume);
            target.Shrinkage=colony=>pirates==null?0:pirates.ShrinkageAt(ColonySystem(colony));
            target.Shrunk=(colony,volume)=>
            {
                int system=ColonySystem(colony);
                pirates.Skim(system,volume);
                localShrinkage.TryGetValue(system,out double before);
                localShrinkage[system]=before+volume;
            };
        }

        private int ColonySystem(int colony)=>economyWorlds[colony].SystemIndex;

        private string CapturePirateState()=>CurrentPirates()?.Capture();

        // Called after the economy is restored. With nothing usable saved, the bases are worked
        // out again from the start of the game up to now.
        private void RestorePirates(string state)
        {
            piratesGalaxy=galaxy;
            pirates=BuildPirates();
            if(!string.IsNullOrEmpty(state)&&!pirates.Restore(state))
                Debug.LogWarning("UniCom: the saved pirate bases could not be read, so they were started again.");
        }

        private PirateEconomy BuildPirates()
        {
            localShrinkage.Clear();
            int count=galaxy.Stars.Count;
            var x=new double[count];
            var z=new double[count];
            var empty=new bool[count];
            var rim=new bool[count];
            var targets=new bool[count];
            for(int i=0;i<count;i++)
            {
                var star=galaxy.Stars[i];
                x[i]=star.Position.x;
                z[i]=star.Position.z;
                // Where a Freeport may appear: nobody living there, no jump bridge and no UniCom,
                // and only the Mids or the Rim. System 0 is Unity's.
                var region=galaxy.GetRegion(star.Position);
                rim[i]=region==GalaxyChunkPrototype.GalacticRegion.Rim;
                empty[i]=i>0&&star.ColonyCount==0&&star.StationCount==0&&galaxy.CutOff(i)&&star.UniComAuthority==0&&!GalaxyChunkPrototype.IsNaturallyIsolated(star.StarType)&&
                    (rim[i]||region==GalaxyChunkPrototype.GalacticRegion.Mids);
                // An Incursion needs UniCom to fight and stations to raid.
                targets[i]=star.UniComAuthority>0&&star.OrdinaryStationCount>0;
            }
            var havens=new List<int>();
            foreach(var body in galaxy.Bodies)
                if(body.StationType==Archetype.PirateHaven&&body.Kind==GalaxyChunkPrototype.BodyKind.Station&&!body.Freeport)havens.Add(body.SystemIndex);
            var built=new PirateEconomy(galaxy.GalaxySeed,x,z,empty,havens,rim,targets);
            built.Launched=incursion=>Log(ShipLog.Category.Communications,"ComSec: pirate Incursion reported in "+
                galaxy.Stars[incursion.System].Name+". All shipping exercise caution.");
            built.Ended=incursion=>Log(ShipLog.Category.Communications,"ComSec: the Incursion in "+
                galaxy.Stars[incursion.System].Name+" has been driven off.");
            return built;
        }

        // What outlaw events need to know: the base whose zone holds this place.
        private WorldTraffic.PirateCover PirateCoverAt(int system,Vector3 position)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null)return default;
            // An Incursion's base holds its target, whoever else's zone reaches it.
            Incursion incursion=system>=0?current.IncursionAt(system):null;
            PirateBase one=incursion!=null?incursion.Base:system>=0?current.CoverOf(system):current.CoverAt(position.x,position.z);
            if(one==null)return default;
            var cover=new WorldTraffic.PirateCover{Covered=true,Incursion=incursion!=null};
            // A Haven's ships wear its outfit's colours; a Freeport's are plain pirates.
            if(one.Haven)
                foreach(var body in galaxy.Bodies)
                    if(body.StationType==Archetype.PirateHaven&&body.SystemIndex==one.System){cover.Outfit=body.Outfit;break;}
            return cover;
        }

        private string PirateBaseName(PirateBase one)
        {
            if(one.Haven)
                foreach(var body in galaxy.Bodies)
                    if(body.StationType==Archetype.PirateHaven&&body.SystemIndex==one.System)return body.Name;
            return galaxy.FreeportName(one.Number);
        }

        private void AppendPirateReport(StringBuilder text)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null)return;
            text.Append("\nPIRATE BASES (strength ").Append(PirateEconomy.MinimumStrength).Append(" to ").Append(PirateEconomy.MaximumStrength)
                .Append(" | systems in zone | colonies in zone)\n");
            double now=current.Cycles*PirateEconomy.CycleSeconds;
            foreach(var one in current.Bases)
            {
                int systems=0,colonies=0;
                for(int i=0;i<galaxy.Stars.Count;i++)
                {
                    if(!current.InZone(one,i))continue;
                    systems++;
                    colonies+=galaxy.Stars[i].ColonyCount;
                }
                text.Append(PirateBaseName(one)).Append(one.Haven?" (Haven, in ":" (in ").Append(galaxy.Stars[one.System].Name).Append("): ")
                    .Append(one.Strength.ToString("0.0")).Append(" | ")
                    .Append(systems).Append(" | ").Append(colonies);
                if(!one.Haven)text.Append(" | ").Append(((now-one.Born)/3600).ToString("0.0")).Append(" hours old");
                text.Append(one.Known?" | known to you":" | not yet found");
                text.Append("\n    loot in hand ").Append(one.Loot.ToString("N0")).Append(" m³ | taken in all ").Append(one.Taken.ToString("N0"))
                    .Append(" m³ | strength an hour: background +").Append(one.ClimbPerHour.ToString("0.00"))
                    .Append(", loot +").Append(current.Gain(one).ToString("0.00")).Append('\n');
            }
            foreach(var incursion in current.Incursions)
                text.Append("Incursion: ").Append(PirateBaseName(incursion.Base)).Append(" on ").Append(galaxy.Stars[incursion.System].Name)
                    .Append(" | pirate force ").Append(incursion.Force.ToString("0.0")).Append(" of ").Append(PirateEconomy.IncursionForce)
                    .Append(" | about ").Append((incursion.Force/incursion.DrainPerHour).ToString("0.0")).Append(" hours left\n");
            AppendZoneShortages(text,current);
            if(current.FreeportCount==0)text.Append("No Freeports at present.\n");
            foreach(var gone in current.Lost)
                text.Append("Destroyed: ").Append(galaxy.FreeportName(gone.Number)).Append(" (in ").Append(galaxy.Stars[gone.System].Name).Append("), at ")
                    .Append((gone.Died/3600).ToString("0.0")).Append(" hours, after ").Append(((gone.Died-gone.Born)/3600).ToString("0.0")).Append(" hours.\n");
        }

        // How much worse off colonies inside the zones are.
        private void AppendZoneShortages(StringBuilder text,PirateEconomy current)
        {
            if(economy==null)return;
            var counts=new int[2];
            var critical=new int[2];
            foreach(var colony in economy.Colonies)
            {
                int system=ColonySystem(colony.Index);
                int inside=current.Bases.Exists(one=>current.InZone(one,system))?1:0;
                counts[inside]++;
                for(int g=0;g<EconomySimulation.Goods;g++)
                    if(colony.Critical((EconomyGood)g)){critical[inside]++;break;}
            }
            text.Append("Colonies with a critical shortage: in pirate zones ").Append(critical[1]).Append(" of ").Append(counts[1])
                .Append(" | elsewhere ").Append(critical[0]).Append(" of ").Append(counts[0]).Append('\n');
        }

        // Developer test: an Incursion on the player's system at once, by the base covering it or
        // else the nearest.
        private void StartIncursionHere()
        {
            PirateEconomy current=CurrentPirates();
            if(current==null||worldTraffic==null)return;
            int system=worldTraffic.SystemAt(ship.position);
            if(system<0||galaxy.Stars[system].UniComAuthority<=0)
            {Log(ShipLog.Category.Systems,"Devtools: an Incursion needs a system with UniCom Authority.");return;}
            PirateBase one=current.CoverOf(system)??RaiderBase(GalaxyChunkPrototype.PirateOutfit.None,ship.position);
            if(one==null||current.Launch(one,system)==null)
                Log(ShipLog.Category.Systems,"Devtools: no Incursion could start here; one may be under way already.");
        }

        // Goods the player sells at a Haven or Freeport are loot to it. A unit fills one m³.
        private void SupplyPirates(int quantity)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null||!GalaxyChunkPrototype.IsOutlawStation(dockedStation.StationType))return;
            // A destroyed Freeport's station is still there to trade at, but has no base behind it.
            PirateBase one=current.Bases.Find(b=>b.Haven!=dockedStation.Freeport&&b.System==dockedStation.SystemIndex);
            if(one!=null){current.Seize(one,quantity);economyTextCycle=-1;}
        }

        // Ships the player destroys in an Incursion bring its end nearer or put it off. Outside
        // one, each pirate destroyed weakens its base.
        private void CountIncursionKill(WorldTraffic.Npc victim)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null||worldTraffic==null)return;
            Incursion incursion=current.IncursionAt(worldTraffic.SystemAt(victim.Position));
            if(incursion==null){HuntPirate(current,victim);return;}
            if(victim.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)current.Reinforce(incursion,-1);
            else if(victim.Authority!=WorldTraffic.Organization.None)current.Reinforce(incursion,1);
        }

        private void HuntPirate(PirateEconomy current,WorldTraffic.Npc victim)
        {
            if(victim.Affiliation!=WorldTraffic.Npc.Allegiance.Pirate)return;
            PirateBase one=RaiderBase(victim.Outfit,victim.Position);
            if(one==null)return;
            // The developer report is otherwise redrawn only each market cycle.
            economyTextCycle=-1;
            if(current.Hunt(one))
                Log(ShipLog.Category.Intelligence,PirateBaseName(one)+" has been destroyed.");
        }

        // The balance of an Incursion in the player's system, across the top of the screen.
        private void DrawIncursionBar()
        {
            PirateEconomy current=pirates;
            if(current==null||piratesGalaxy!=galaxy||worldTraffic==null||ship==null)return;
            int system=worldTraffic.SystemAt(ship.position);
            Incursion incursion=system>=0?current.IncursionAt(system):null;
            if(incursion==null)return;
            float width=Mathf.Min(460f,Screen.width-40f);
            var bar=new Rect((Screen.width-width)*.5f,PlayerStatusFullInset+24f,width,10f);
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=12};
            GUI.Label(new Rect(bar.x,bar.y-18f,width,18f),"INCURSION | UniCom against "+PirateBaseName(incursion.Base),style);
            float held=(float)(PirateEconomy.UniComFigure(galaxy.Stars[system].UniComAuthority));
            float share=held/(held+(float)incursion.Force);
            Color old=GUI.color;
            GUI.color=new Color(.25f,.55f,1f,.95f);
            GUI.DrawTexture(new Rect(bar.x,bar.y,width*share,bar.height),Texture2D.whiteTexture);
            GUI.color=new Color(.9f,.15f,.12f,.95f);
            GUI.DrawTexture(new Rect(bar.x+width*share,bar.y,width*(1f-share),bar.height),Texture2D.whiteTexture);
            GUI.color=old;
        }

        // Developer tests for the report window.
        private void DrawPirateReportButtons(float x,float y,float width)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null)return;
            float quarter=(width-18f)/4f;
            if(GUI.Button(new Rect(x,y,quarter,26f),"Spawn a Freeport")){current.SpawnFreeport();economyTextCycle=-1;}
            if(GUI.Button(new Rect(x+quarter+6f,y,quarter,26f),"Pirates +20")){current.Adjust(20);economyTextCycle=-1;}
            if(GUI.Button(new Rect(x+2*(quarter+6f),y,quarter,26f),"Pirates -20")){current.Adjust(-20);economyTextCycle=-1;}
            if(GUI.Button(new Rect(x+3*(quarter+6f),y,quarter,26f),revealPirateBases?"Hide unfound":"Reveal on map"))revealPirateBases=!revealPirateBases;
        }
    }
}
