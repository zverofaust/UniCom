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
            string block=ShipCatalogue.Block(id,"spriteFx");
            var result=block==null?new ShipSpriteFx():JsonUtility.FromJson<ShipSpriteFx>(block);
            if(result==null)result=new ShipSpriteFx();
            result.shipId=id;
            if(result.contrails==null)result.contrails=Array.Empty<Vector3>();
            if(result.exhausts==null)result.exhausts=Array.Empty<EngineExhaust>();
            return result;
        }
    }
}
