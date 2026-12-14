using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Freighters and transports are the economy's shipments (step 6c). A ship is made for a
    // sailing that passes close enough to be simulated, placed where the clock says it should be,
    // and then flies like any other ship, following the sailing's route through jump bridges.
    // See Design/TrafficDirector.md.
    public sealed partial class WorldTraffic
    {
        // What the game hands over so that cargo ships can be made.
        internal sealed class CargoFeed
        {
            public EconomySimulation Economy;
            public double Now;
            // The station (or colony world) a colony's cargo ships use.
            public Func<int, GalaxyChunkPrototype.Body> Port;
            public Func<int, int, List<StationAllocation.TripLeg>> Route;
        }

        // One flight of a sailing, between two ports or bridges.
        internal struct CargoHop
        {
            public GalaxyChunkPrototype.Body From, To;
            // When the schedule has the ship at the end of this flight.
            public double Ends;
            public double Seconds;
        }

        internal sealed class CargoShip
        {
            public int RunId;
            public List<CargoHop> Hops;
            public bool Loaded;
            // When the whole sailing is due.
            public double Ends;
            public int Hop;
            // Removed only because it was too far away: it is made again if it comes back in reach.
            public bool Dropped;
            // Set only for the Mule of a Shipment Hijack (HijackTraffic.cs).
            public string Job;
            public bool Hunted,Arrived;
        }

        internal Func<CargoFeed> CargoSource;
        private const float CargoSyncSeconds = 1f;
        // A sailing seen this soon after leaving a station is shown pulling out of it.
        private const double JustLeft = 10;
        private readonly Dictionary<int, Npc> cargoShips = new Dictionary<int, Npc>();
        private readonly HashSet<int> cargoPresent = new HashSet<int>();
        private readonly List<int> cargoGone = new List<int>();
        // Each sailing's flights and times, worked out once.
        private readonly Dictionary<int, List<CargoHop>> cargoRoutes = new Dictionary<int, List<CargoHop>>();
        private readonly List<float> cargoFlights = new List<float>();
        private readonly List<Sprite> freighterHulls = new List<Sprite>(), transportHulls = new List<Sprite>();
        private Sprite governmentHull;
        private EconomySimulation cargoEconomy;
        private double cargoNow;
        private float cargoTimer;

        private void LoadCargoHulls(IEnumerable<Sprite> sprites, ICollection<string> reserved)
        {
            foreach (var sprite in sprites)
            {
                string id = ShipCatalogue.IdOf(sprite);
                if (id == "transport_herakles_unicom") governmentHull = sprite;
                if (ShipCatalogue.IsUniCom(id) || reserved.Contains(id)) continue;
                if (ShipCatalogue.IsType(sprite, "freighter")) freighterHulls.Add(sprite);
                else if (ShipCatalogue.IsType(sprite, "transport")) transportHulls.Add(sprite);
            }
        }

        private void TickCargo(float dt)
        {
            cargoNow += dt;
            cargoTimer -= dt;
            if (cargoTimer > 0f || CargoSource == null) return;
            cargoTimer = CargoSyncSeconds;
            var feed = CargoSource();
            if (feed == null || feed.Economy == null) return;
            if (feed.Economy != cargoEconomy) { cargoEconomy = feed.Economy; cargoShips.Clear(); cargoRoutes.Clear(); }
            cargoNow = feed.Now;
            HoldUpSailings();

            cargoPresent.Clear();
            foreach (var run in feed.Economy.Runs())
            {
                // Merchants stay as records.
                if (run.Type == EconomyCarrier.Merchant) continue;
                cargoPresent.Add(run.Id);
                if (cargoNow < run.DepartAt || cargoNow >= run.ArriveAt) continue;
                if (cargoShips.TryGetValue(run.Id, out var known) && !(known.Retired && known.Run.Dropped)) continue;
                var made = CreateCargoShip(feed, run);
                if (made != null) cargoShips[run.Id] = made;
            }
            // A ship still about after its sailing is over has handed its goods on.
            foreach (var entry in cargoShips)
                if (entry.Value.Run.Loaded && !entry.Value.Retired && !cargoPresent.Contains(entry.Key))
                {
                    entry.Value.Cargo.Clear();
                    entry.Value.Run.Loaded = false;
                }
            // Forget sailings that are over once their ships have gone.
            cargoGone.Clear();
            foreach (var entry in cargoShips)
                if (!cargoPresent.Contains(entry.Key) && entry.Value.Retired) cargoGone.Add(entry.Key);
            foreach (int id in cargoGone) cargoShips.Remove(id);
            cargoGone.Clear();
            foreach (var entry in cargoRoutes)
                if (!cargoPresent.Contains(entry.Key)) cargoGone.Add(entry.Key);
            foreach (int id in cargoGone) cargoRoutes.Remove(id);
        }

        // Interdicted, stunned, towed, surrendered and abandoned ships' goods wait for them. So does
        // a loaded ship flown near the player that is running behind its schedule.
        private void HoldUpSailings()
        {
            foreach (var entry in cargoShips)
            {
                var npc = entry.Value;
                if (npc.Retired) continue;
                bool held = npc.HailRestrained || npc.ModuleTowed || Time.time < npc.ModuleStunnedUntil;
                bool late = !npc.Data && (npc.State == State.Transit || npc.State == State.Jumping ) &&
                    npc.Run.Loaded && npc.Run.Ends - cargoNow < EconomySimulation.DelayMargin;
                if (!held && !late) continue;
                double shift = cargoEconomy.Delay(entry.Key, held ? CargoSyncSeconds : 0, cargoNow);
                if (shift <= 0) continue;
                npc.Run.Ends += shift;
                for (int i = 0; i < npc.Run.Hops.Count; i++)
                {
                    var hop = npc.Run.Hops[i];
                    hop.Ends += shift;
                    npc.Run.Hops[i] = hop;
                }
                cargoRoutes.Remove(entry.Key);
            }
        }

        // Destroying a cargo ship loses its carrier and everything it was to carry.
        internal void CargoShipDestroyed(Npc npc)
        {
            if (npc.Run != null && npc.Run.Job == null) cargoEconomy?.LoseSailing(npc.Run.RunId);
        }

        // Goods taken from a cargo ship leave its shipment; the ship itself carries on.
        internal void CargoTaken(Npc npc, Commodity commodity, int quantity)
        {
            // Black Market Goods aboard are never part of a shipment.
            if (npc.Run == null || npc.Run.Job != null || commodity == Commodity.BlackMarketGoods) return;
            int good = commodity == Commodity.Pharmaceuticals ? 6 : (int)commodity;
            cargoEconomy?.TakeCargo(npc.Run.RunId, good, quantity);
        }

        // The flights of a sailing: from port to bridge, bridge to bridge and bridge to port.
        private List<CargoHop> CargoHops(CargoFeed feed, in EconomyRun run)
        {
            var from = feed.Port(run.From);
            var to = feed.Port(run.To);
            if (from == null || to == null || from == to) return null;
            var hops = new List<CargoHop>();
            var at = from;
            foreach (var leg in feed.Route(run.From, run.To))
            {
                if (!leg.Jump) continue;
                GalaxyChunkPrototype.Body entry = null, exit = null;
                foreach (var pair in bridgePairs)
                    if (pair.Key.SystemIndex == leg.FromSystem && pair.Value.SystemIndex == leg.ToSystem)
                    { entry = pair.Key; exit = pair.Value; break; }
                if (entry == null) return null;
                hops.Add(new CargoHop { From = at, To = entry });
                at = exit;
            }
            hops.Add(new CargoHop { From = at, To = to });
            return hops;
        }

        // The flights with their share of the sailing's scheduled time.
        private List<CargoHop> TimedRoute(CargoFeed feed, in EconomyRun run)
        {
            if (cargoRoutes.TryGetValue(run.Id, out var known)) return known;
            var hops = CargoHops(feed, run);
            if (hops != null)
            {
                Measure(hops);
                for (int i = 0; i < hops.Count; i++)
                {
                    var hop = hops[i];
                    TrafficDirector.FlightTimes(cargoFlights, run.ArriveAt - run.DepartAt, i,
                        out double starts, out double seconds);
                    hop.Seconds = seconds;
                    hop.Ends = run.DepartAt + starts + seconds;
                    hops[i] = hop;
                }
            }
            cargoRoutes[run.Id] = hops;
            return hops;
        }

        private void Measure(List<CargoHop> hops)
        {
            cargoFlights.Clear();
            foreach (var hop in hops) cargoFlights.Add(Vector3.Distance(hop.From.Position, hop.To.Position));
        }

        private Npc CreateCargoShip(CargoFeed feed, in EconomyRun run)
        {
            var hops = TimedRoute(feed, run);
            if (hops == null) return null;
            Measure(hops);
            double duration = run.ArriveAt - run.DepartAt;
            int current = TrafficDirector.FlightAt(cargoFlights, duration, cargoNow - run.DepartAt,
                out float fraction, out _);
            // Between bridges: it is made on the other side.
            if (current < 0) return null;

            var leg = hops[current];
            int system = leg.From.SystemIndex;
            Vector3 roughly = Vector3.Lerp(leg.From.Position, leg.To.Position, fraction);
            if (!(system == leg.To.SystemIndex && IsSystemTracked(system)) &&
                DistanceToObserver(roughly) > TrafficDirector.TrackedRange) return null;

            Sprite sprite = run.Military ? governmentHull : null;
            if (sprite == null)
            {
                var hulls = run.Type == EconomyCarrier.Freighter ? freighterHulls : transportHulls;
                if (hulls.Count == 0) return null;
                // The same carrier is always the same hull.
                sprite = hulls[run.CarrierId % hulls.Count];
            }
            var definition = ShipDefinition.Resolve(ShipCatalogue.IdOf(sprite));
            var npc = new Npc
            {
                Definition = definition, Sprite = sprite, Role = Role.Hauler, Home = leg.From,
                Run = new CargoShip { RunId = run.Id, Hops = new List<CargoHop>(hops), Hop = current, Loaded = run.Loaded, Ends = run.ArriveAt }
            };
            if (definition.id == "transport_herakles_unicom")
            {
                npc.Affiliation = Npc.Allegiance.UniCom;
                npc.Authority = Organization.ComSec;
            }
            npc.Id = ++nextId;
            SetCargoHop(npc, current);
            npc.Position = npc.PreviousPosition = Vector3.Lerp(npc.A, npc.B, fraction);
            npc.State = State.Transit;
            LoadShipment(npc, feed.Economy, run);

            bool leaving = current == 0 && cargoNow - run.DepartAt <= JustLeft &&
                leg.From.Kind == GalaxyChunkPrototype.BodyKind.Station;
            Vector3 delta = npc.B - npc.A;
            if (delta.sqrMagnitude > .01f) npc.FlightHeading = delta.normalized;
            if (leaving)
            {
                npc.Position = npc.PreviousPosition = npc.A;
                if (FlownFrom(npc.Position)) BeginNpcUndock(npc, leg.From);
            }
            else if (fraction > .05f && fraction < .95f)
            {
                // Met part-way: already under drive, never stopped in open space.
                npc.Velocity = npc.FlightHeading * Mathf.Max(definition.maxSpeed, definition.rdInSystemSpeed);
                npc.Relativistic = true;
            }
            AddJourneyShip(npc);
            return npc;
        }

        private void SetCargoHop(Npc npc, int index)
        {
            npc.Run.Hop = index;
            var hop = npc.Run.Hops[index];
            npc.Home = hop.From;
            npc.Destination = hop.To;
            RouteEnds(npc, hop.From, hop.To, out Vector3 a, out Vector3 b);
            npc.A = a;
            npc.B = b;
            npc.GravityIntervals.Clear();
            BuildGravityIntervals(npc);
        }

        // The shipment's real goods, as much as the hull shows.
        private void LoadShipment(Npc npc, EconomySimulation economy, in EconomyRun run)
        {
            npc.Cargo.Clear();
            int room = Mathf.Max(0, Mathf.FloorToInt(npc.Definition.cargoCapacity));
            // The same small chance of contraband as other traffic.
            double contraband = cargoRandom.NextDouble();
            int illicit = contraband < .001 ? cargoRandom.Next(50, 501) : contraband < .05 ? cargoRandom.Next(1, 21) : 0;
            npc.Cargo.Add(Commodity.BlackMarketGoods, Mathf.Min(room, illicit));
            room -= npc.Cargo.Total;
            if (!run.Loaded) return;
            double[] goods = economy.CargoOf(run.Id);
            if (goods == null) return;
            for (int good = 0; good < goods.Length && room > 0; good++)
            {
                int quantity = Mathf.Min(room, Mathf.RoundToInt((float)goods[good]));
                if (quantity <= 0) continue;
                // The economy's seventh good is the commodity after Black Market Goods.
                npc.Cargo.Add(good == 6 ? Commodity.Pharmaceuticals : (Commodity)good, quantity);
                room -= quantity;
            }
        }
    }
}
