using System;
using UnityEngine;

namespace UniCom.Prototype
{
    public enum WeaponKind { Flak, Gauss, PlasmaBlaster, Laser, PlasmaCannon, Railgun, Missile, Torpedo, MassDriver, ParticleLance }
    public enum WeaponAmmo { None, Kinetic, Plasma, Missile, Torpedo }
    public enum WeaponGroup { Primary, Secondary, Tertiary }
    public enum WeaponMode { HoldFire, ManualFire, AutonomousFire }

    // Balance values are provisional, in simulation units and seconds.
    public sealed class WeaponDefinition
    {
        public readonly WeaponKind Kind;
        public readonly WeaponAmmo Ammo;
        public readonly float Damage, Range, Reload, Speed, Tracking, Dispersion, Precision, AimTime, AmmoVolume, BeamDuration;
        public WeaponDefinition(WeaponKind kind, WeaponAmmo ammo, float damage, float range, float reload, float speed, float tracking, float dispersion, float precision, float aimTime, float ammoVolume, float beamDuration = 0)
        {
            Kind=kind; Ammo=ammo; Damage=damage; Range=range; Reload=reload*(kind==WeaponKind.Flak||kind==WeaponKind.Gauss?.25f:.5f); Speed=speed*1.5f; Tracking=tracking;
            Dispersion=dispersion; Precision=precision; AimTime=aimTime; AmmoVolume=ammoVolume; BeamDuration=beamDuration*.5f;
        }
        public static WeaponDefinition Get(WeaponKind kind)
        {
            switch(kind)
            {
                case WeaponKind.Flak: return new WeaponDefinition(kind,WeaponAmmo.Kinetic,1.25f,65,.5f,220,360,12,2,1,.01f);
                case WeaponKind.Gauss: return new WeaponDefinition(kind,WeaponAmmo.Kinetic,2.5f,120,.5f,220,180,7,1,1.5f,.05f);
                case WeaponKind.PlasmaBlaster: return new WeaponDefinition(kind,WeaponAmmo.Plasma,11.7f,80,.65f,220,150,9,2,1.5f,.08f);
                case WeaponKind.Laser: return new WeaponDefinition(kind,WeaponAmmo.None,40,130,3,0,120,3,.2f,1,0,2);
                case WeaponKind.PlasmaCannon: return new WeaponDefinition(kind,WeaponAmmo.Plasma,180,100,8,220,70,8,1,2,.5f);
                case WeaponKind.Railgun: return new WeaponDefinition(kind,WeaponAmmo.Kinetic,65,220,5,300,60,5,.2f,3,.5f);
                case WeaponKind.Missile: return new WeaponDefinition(kind,WeaponAmmo.Missile,8,220,12,180,180,0,0,2.5f,.1f);
                case WeaponKind.Torpedo: return new WeaponDefinition(kind,WeaponAmmo.Torpedo,100,260,10,150,45,0,0,2.5f,1);
                case WeaponKind.MassDriver: return new WeaponDefinition(kind,WeaponAmmo.Kinetic,250,400,15,300,15,4,.1f,5,5);
                case WeaponKind.ParticleLance: return new WeaponDefinition(kind,WeaponAmmo.None,560,320,25,0,5,2,.1f,5,0,3);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }

    [Serializable]
    public sealed class WeaponMount
    {
        public WeaponKind kind;
        public WeaponGroup group;
        public Vector2 localPosition;
        public float bearing;
        [Range(0,360)] public float autonomousArc=90;
        public static float ManualArcFor(float arc) => Mathf.Clamp(arc,0f,360f);
        public float manualArc => ManualArcFor(autonomousArc);
        [Min(1)] public int salvoSize=1;

        public bool ContainsBearing(float localBearing, bool manual)
        {
            // Manual precision affects dispersion, not physical traverse.
            float arc=Mathf.Clamp(autonomousArc,0f,360f);
            return Mathf.Abs(Mathf.DeltaAngle(bearing,localBearing))<=arc*.5f;
        }
    }

    public sealed class WeaponMountState
    {
        public readonly WeaponMount Mount;
        public readonly WeaponDefinition Definition;
        public float ReloadRemaining, AimProgress;
        public WeaponMountState(WeaponMount mount)
        {
            Mount=mount ?? throw new ArgumentNullException(nameof(mount));
            Definition=WeaponDefinition.Get(mount.kind);
        }
        public float CurrentDispersion => Mathf.Lerp(Definition.Dispersion,Definition.Precision,Mathf.Clamp01(AimProgress));
        public void Tick(float dt,float powerFactor,bool aiming)
        {
            dt=Mathf.Max(0,dt);
            ReloadRemaining=Mathf.Max(0,ReloadRemaining-dt*Mathf.Max(0,powerFactor));
            AimProgress=aiming&&powerFactor>0?Mathf.Clamp01(AimProgress+dt*powerFactor/Mathf.Max(.01f,Definition.AimTime)):0;
        }
    }
}
