# Exploration and intelligence
**IMPLEMENTED:** distinct known, scanned and explored system sets; entering system radius marks explored and reveals connected star names. Unknown stars use neutral symbols. Sector discovery separate. Stations and jump gates intended hidden until system visit, then charted without range limit; verify rendering and hit testing. Current discovery sets are in memory, not durable saves. Trade lead station links select destination and make system known without exploring it. Wormholes have independent discovery.

**APPROVED:** hidden interstellar wormholes, chart both ends after traversal; persistent pirate havens and hidden installations, temporary POIs (roughly 24h proposed tuning), rogue bodies, wrecks, derelicts and salvage. Spawn proximity instances; avoid simulating everything everywhere. Market information partial and potentially stale. Galactic Market Receiver and Stellar Cartography Bay are specialist equipment.

**VERIFY:** exact POI implementation, wormhole counts and save behavior. Sources: StellarDiscovery.cs, SensorDisplay.cs, StationContacts.cs. See [Economy](Economy.md).
