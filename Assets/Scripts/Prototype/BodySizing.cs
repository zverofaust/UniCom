using UnityEngine;

namespace UniCom.Prototype
{
    // Gas giant moon classes, and the final sizes of planets and moons.
    public sealed partial class GalaxyChunkPrototype
    {
        private const float GasGiantMoonScale=.5f;
        private const float SmallestBodyScale=.75f;

        private static bool OrbitsGasGiant(BodyKind kind,Body parentBody)=>
            kind==BodyKind.Moon && parentBody!=null && parentBody.Kind==BodyKind.GasGiant;

        // Desert, temperate and ocean moons are not allowed around gas giants.
        // Only those are rerolled, and never into Y, so colonies and stations stay put.
        private char GasGiantMoonClass(char rolled,int system,string name)
        {
            if(rolled!='H' && rolled!='M' && rolled!='O')return rolled;
            const string replacements="DKL";
            return replacements[(int)((uint)StableArtHash(system,name,109)%(uint)replacements.Length)];
        }

        // Runs after everything is placed. LayoutRadius keeps the original size, so
        // orbits, stations, system boundaries and existing saves do not move.
        private void ApplyBodySizes()
        {
            foreach(var body in Bodies)
            {
                if(!IsOffsetPlanet(body.Kind))continue;
                float radius=body.LayoutRadius;
                if(OrbitsGasGiant(body.Kind,body.Parent))radius*=GasGiantMoonScale;
                // Seeded by galaxy, system and name: the same body keeps its size.
                uint roll=(uint)StableArtHash(body.SystemIndex,body.Name,107)%1001u;
                body.Radius=radius*Mathf.Lerp(SmallestBodyScale,1f,roll/1000f);
                if(body.ArtworkVisual!=null && body.ArtworkSprite!=null)
                {
                    float size=Mathf.Max(.01f,Mathf.Max(body.ArtworkSprite.bounds.size.x,
                        body.ArtworkSprite.bounds.size.y));
                    body.ArtworkVisual.localScale=Vector3.one*(2f*body.Radius/size);
                }
                RefreshDefocus(body);
            }
        }
    }
}
