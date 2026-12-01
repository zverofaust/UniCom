using System;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed class WeaponMagazine
    {
        private readonly float[] volumes=new float[5];
        public float Capacity { get; private set; }
        public float Used => volumes[1]+volumes[2]+volumes[3]+volumes[4];
        public WeaponMagazine(float capacity) { Capacity=Mathf.Max(0,capacity); }
        public float Available(WeaponAmmo ammo) => ammo==WeaponAmmo.None?0:volumes[(int)ammo];
        public float Add(WeaponAmmo ammo,float volume)
        {
            if(ammo==WeaponAmmo.None||volume<=0||float.IsNaN(volume))return 0;
            float added=Mathf.Min(volume,Mathf.Max(0,Capacity-Used));
            volumes[(int)ammo]+=added;
            return added;
        }
        public bool TryConsume(WeaponAmmo ammo,float volume)
        {
            if(volume<0||float.IsNaN(volume)||float.IsInfinity(volume))return false;
            if(ammo==WeaponAmmo.None)return true;
            int i=(int)ammo;
            if(volumes[i]<volume)return false;
            volumes[i]-=volume;
            return true;
        }
        public void Clear() { Array.Clear(volumes,0,volumes.Length); }
    }

    public sealed class WeaponGroupControls
    {
        private readonly WeaponMode[] modes={WeaponMode.HoldFire,WeaponMode.HoldFire,WeaponMode.HoldFire};
        public WeaponMode Get(WeaponGroup group) => modes[(int)group];
        public void Set(WeaponGroup group,WeaponMode mode) { modes[(int)group]=mode; }
        public bool AllowsManual(WeaponGroup group) => Get(group)==WeaponMode.ManualFire;
        public bool AllowsAutonomous(WeaponGroup group) => Get(group)==WeaponMode.AutonomousFire;
    }
}
