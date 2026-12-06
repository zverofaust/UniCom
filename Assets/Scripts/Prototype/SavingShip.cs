using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UniCom.Prototype
{
    // Saving and restoring the player's ship, cargo and position. See Design/Persistence.md.
    public sealed partial class SpaceMovementPrototype
    {
        private SavedShip CaptureShip()
        {
            ShipDefinition definition=activeShipDefinition;
            var durability=ship.GetComponent<ShipDurability>();
            Vector3 position=ship.position;
            float heading=ship.eulerAngles.y;
            // A bridge or wormhole transit in progress is saved as already completed.
            if(jumpTransitActive&&jumpTransitDestination!=null)
            {
                position=jumpTransitDestination.Position+jumpTransitHeading*JumpBridgeArrivalOffset;
                heading=Quaternion.LookRotation(jumpTransitHeading,Vector3.up).eulerAngles.y;
            }
            return new SavedShip
            {
                shipId=definition.id,
                upgradeSteps=(int[])definition.upgradeSteps.Clone(),
                upgradeInvestment=definition.upgradeInvestment,
                modules=(string[])InstalledModuleIds.Clone(),
                moduleInvestment=definition.moduleInvestment,
                hull=durability.Hull,
                shields=durability.Shields,
                systemPower=(int[])systemPower.Clone(),
                moduleStates=CaptureModules(),
                cargo=CaptureCargo(),
                stolenCargo=playerCargo.CaptureStolen(marketTime),
                x=position.x,
                y=position.y,
                z=position.z,
                heading=heading,
                dockedBody=IsDocked?galaxy.Bodies.IndexOf(dockedStation):-1,
                dockedName=IsDocked?dockedStation.Name:"",
                wrecked=playerWrecked,
                recoveryOffer=recoveryOffer
            };
        }

        private SavedModule[] CaptureModules()
        {
            SyncModuleStates();
            var saved=new List<SavedModule>();
            foreach(var pair in moduleStates)
            {
                ModuleState state=pair.Value;
                float cooldown=Mathf.Max(0f,state.readyAt-Time.time);
                // A deployed probe is lost on quitting, so it starts the cooldown it would have on expiry.
                if(pair.Key=="probe"&&state.active)cooldown=ProbeCooldown;
                saved.Add(new SavedModule{id=pair.Key,power=state.power,charges=state.charges,cooldownSeconds=cooldown});
            }
            return saved.ToArray();
        }

        private SavedCargo[] CaptureCargo()
        {
            var saved=new List<SavedCargo>();
            foreach(WorldTraffic.Commodity commodity in Enum.GetValues(typeof(WorldTraffic.Commodity)))
            {
                int quantity=playerCargo.Quantity(commodity);
                if(quantity<=0)continue;
                saved.Add(new SavedCargo
                {
                    commodity=commodity.ToString(),
                    quantity=quantity,
                    averageCost=playerAverageCosts[(int)commodity].ToString(CultureInfo.InvariantCulture)
                });
            }
            return saved.ToArray();
        }

        // Whether this version of the game still has the saved ship. Needs no galaxy to be running.
        private static bool SavedShipAvailable(PilotSave save)
        {
            if(save.version<PilotSave.ShipVersion||save.shipState.shipId=="lifepod")return true;
            string sprite=ShipDefinition.Resolve(save.shipState.shipId).sprite;
            return Array.Exists(Resources.LoadAll<Sprite>("Ships"),candidate=>candidate.name==sprite);
        }

        // Order matters: ship, upgrades and modules set the limits that the later values are held to.
        private void RestoreShip(SavedShip save)
        {
            var runtime=ship.GetComponent<ShipSpriteRuntime>();
            RestoreHull(runtime,save);
            if(save.systemPower!=null&&save.systemPower.Length==systemPower.Length)
            {
                for(int i=0;i<systemPower.Length;i++)systemPower[i]=Mathf.Clamp(save.systemPower[i],0,6);
            }
            ApplyShipDefinition(activeShipDefinition);
            combatShipId=null;
            EnsureCombatShip();
            playerDurability.Initialize(activeShipDefinition);
            playerDurability.Restore(save.hull,save.shields);
            RestoreModules(save.moduleStates);
            RestoreCargo(save);
            RestorePosition(save);
            if(save.wrecked)
            {
                playerWrecked=true;
                runtime.SetShipVisible(false);
            }
            else RestoreDocking(save);
            UpdateStellarDiscovery();
        }

        private void RestoreHull(ShipSpriteRuntime runtime,SavedShip save)
        {
            if(save.shipId=="lifepod")
            {
                runtime.SelectLifepod();
                lifepodActive=true;
                return;
            }
            // SavedShipAvailable is checked first. Failing here leaves autosave off, so the file is kept.
            if(!runtime.SelectShip(save.shipId))
            {
                throw new InvalidOperationException("UniCom: saved ship '"+save.shipId+"' is not available.");
            }
            ShipDefinition definition=activeShipDefinition;
            ShipDefinition factory=ShipDefinition.Resolve(definition.id);
            if(save.upgradeSteps!=null)
            {
                for(int i=0;i<definition.upgradeSteps.Length&&i<save.upgradeSteps.Length;i++)
                {
                    definition.upgradeSteps[i]=Mathf.Clamp(save.upgradeSteps[i],0,UpgradeLimit(factory,i));
                }
            }
            definition.upgradeInvestment=save.upgradeInvestment;
            definition.installedModules=save.modules==null?new string[0]:(string[])save.modules.Clone();
            definition.moduleInvestment=save.moduleInvestment;
            definition.NormalizeInstalledModules();
            ApplyPurchasedUpgrades(definition,factory);
        }

        // Modules come back switched off, with their power, charges and remaining cooldown.
        private void RestoreModules(SavedModule[] saved)
        {
            SyncModuleStates();
            if(saved==null)return;
            foreach(SavedModule module in saved)
            {
                if(module==null||module.id==null||!moduleStates.TryGetValue(module.id,out var state))continue;
                state.power=Mathf.Clamp(module.power,0,6);
                state.charges=Mathf.Clamp(module.charges,0,5);
                state.readyAt=Time.time+Mathf.Max(0f,module.cooldownSeconds);
                state.active=false;
            }
        }

        private void RestoreCargo(SavedShip save)
        {
            playerCargo.Clear();
            Array.Clear(playerAverageCosts,0,playerAverageCosts.Length);
            if(save.cargo!=null)
            {
                foreach(SavedCargo item in save.cargo)
                {
                    if(item==null||!Enum.TryParse(item.commodity,out WorldTraffic.Commodity commodity))continue;
                    playerCargo.Add(commodity,item.quantity);
                    if(decimal.TryParse(item.averageCost,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal cost))
                    {
                        playerAverageCosts[(int)commodity]=cost;
                    }
                }
            }
            playerCargo.RestoreStolen(save.stolenCargo);
        }

        // The ship resumes at rest with its drives and autopilot off, as a new galaxy starts them.
        private void RestorePosition(SavedShip save)
        {
            ship.position=new Vector3(save.x,save.y,save.z);
            ship.rotation=Quaternion.Euler(0f,save.heading,0f);
            velocity=Vector3.zero;
            angularVelocity=0f;
            foreach(var trail in contrails)if(trail!=null)trail.Clear();
            PositionCamera(true);
        }

        private void RestoreDocking(SavedShip save)
        {
            if(save.dockedBody<0||save.dockedBody>=galaxy.Bodies.Count)return;
            GalaxyChunkPrototype.Body station=galaxy.Bodies[save.dockedBody];
            if(station.Name!=save.dockedName)
            {
                Debug.LogWarning("UniCom: saved station '"+save.dockedName+"' was not found. Resuming in space.");
                return;
            }
            EnterStationDock(station);
            if(IsDocked)recoveryOffer=save.recoveryOffer;
        }
    }

    public sealed partial class WorldTraffic
    {
        public sealed partial class CargoManifest
        {
            internal SavedStolenLot[] CaptureStolen(double now)
            {
                ExpireStolen(now);
                var saved=new List<SavedStolenLot>();
                foreach(var lot in stolen)
                {
                    saved.Add(new SavedStolenLot{commodity=lot.Commodity.ToString(),system=lot.System,quantity=lot.Quantity,expires=lot.Expires});
                }
                return saved.ToArray();
            }

            // Marks cargo already in the hold as stolen; it does not add any.
            internal void RestoreStolen(SavedStolenLot[] saved)
            {
                if(saved==null)return;
                foreach(SavedStolenLot lot in saved)
                {
                    if(lot==null||lot.quantity<=0||!Enum.TryParse(lot.commodity,out Commodity commodity))continue;
                    stolen.Add(new StolenLot{Commodity=commodity,System=lot.system,Quantity=lot.quantity,Expires=lot.expires});
                }
            }
        }
    }
}
