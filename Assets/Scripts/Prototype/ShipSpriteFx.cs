using System;
using UnityEngine;
namespace UniCom.Prototype
{
    [Serializable] public sealed class EngineExhaust
    {
        public Vector3 position;
        public float width=1f, length=3.2f;
        public Color color=new Color(1f,.34f,.04f);
    }
    [Serializable] public sealed class ShipSpriteFx
    {
        public string shipId;
        public Vector3[] contrails=Array.Empty<Vector3>();
        public EngineExhaust[] exhausts=Array.Empty<EngineExhaust>();
        public static ShipSpriteFx Load(string id)
        {
            var asset=Resources.Load<TextAsset>("ShipSpriteFx/"+id);
            if(asset==null && id.EndsWith("_unicom",StringComparison.Ordinal))
                asset=Resources.Load<TextAsset>("ShipSpriteFx/"+id.Substring(0,id.Length-7));
            var result=asset==null?new ShipSpriteFx():JsonUtility.FromJson<ShipSpriteFx>(asset.text);
            if(result==null)result=new ShipSpriteFx();
            result.shipId=id;
            if(result.contrails==null)result.contrails=Array.Empty<Vector3>();
            if(result.exhausts==null)result.exhausts=Array.Empty<EngineExhaust>();
            return result;
        }
    }
}
