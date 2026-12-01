using System;
using UnityEngine;
namespace UniCom.Prototype
{
    [Serializable] public sealed class AuthoredWeaponMount
    {
        public int id=1, salvo=5;
        public WeaponGroup group=WeaponGroup.Primary;
        public WeaponKind weapon=WeaponKind.Flak;
        public Vector3 pivot;
        public Vector3[] flares={Vector3.zero};
        public float bearing, arc=90f, traverse=360f, salvoInterval=.1f;
        public bool usePivot=true, alternating;
        public float manualArc => WeaponMount.ManualArcFor(arc);
        public WeaponMount ToMount()
        {
            Vector3 p=usePivot?pivot:(flares!=null&&flares.Length>0?flares[0]:pivot);
            return new WeaponMount {kind=weapon,group=group,localPosition=new Vector2(p.x,p.z),bearing=bearing,autonomousArc=arc,salvoSize=weapon==WeaponKind.Missile?Mathf.Max(1,salvo):1};
        }
    }
    [Serializable] public sealed class ShipArmament
    {
        public string shipId;
        public int orientationVersion=1;
        public float magazineCapacity;
        public AuthoredWeaponMount[] mounts=Array.Empty<AuthoredWeaponMount>();
        public static ShipArmament Load(string id)
        {
            var asset=Resources.Load<TextAsset>("ShipArmaments/"+id);
            if(asset==null&&id.EndsWith("_unicom",StringComparison.Ordinal))
                asset=Resources.Load<TextAsset>("ShipArmaments/"+id.Substring(0,id.Length-7));
            if(asset==null)return null;
            var profile=JsonUtility.FromJson<ShipArmament>(asset.text);
            if(profile!=null){profile.shipId=id;if(profile.mounts==null)profile.mounts=Array.Empty<AuthoredWeaponMount>();}
            return profile;
        }
    }
}
