using System.Globalization;
using System.IO;
using UnityEngine;

namespace UniCom.Prototype
{
    // Autosave and resume. The ship itself is handled in SavingShip.cs; see Design/Persistence.md.
    public sealed partial class SpaceMovementPrototype
    {
        private const float AutosaveSeconds=15f;
        private IPilotStore pilotStore;
        private PilotSave savedPilot;
        private bool savedPilotChecked;
        private bool newPilotChosen;
        private bool autosaveActive;
        private float nextAutosave;
        private bool saveFailureReported;
        // Stays set if resuming fails part way, so a half-restored pilot never overwrites the save.
        private bool savingBlocked;

        private IPilotStore PilotStore
        {
            get
            {
                if(pilotStore==null)
                {
                    pilotStore=new LocalPilotStore(Application.persistentDataPath,
                        save=>JsonUtility.ToJson(save,true),
                        json=>JsonUtility.FromJson<PilotSave>(json));
                }
                return pilotStore;
            }
        }

        // Shown before galaxy setup when a saved pilot exists. Returns false when setup should be drawn.
        private bool DrawSavedPilotPrompt()
        {
            if(!savedPilotChecked)
            {
                savedPilot=PilotStore.Load();
                savedPilotChecked=true;
                Debug.Log("UniCom save folder: "+Application.persistentDataPath);
            }
            if(savedPilot==null||newPilotChosen)return false;
            float width=Mathf.Min(480f,Screen.width-24f);
            var panel=new Rect((Screen.width-width)*.5f,Mathf.Max(12f,(Screen.height-250f)*.5f),width,250f);
            GUI.Box(panel,"UNICOM | SAVED PILOT");
            float x=panel.x+18f;
            float inner=width-36f;
            var plain=new GUIStyle(GUI.skin.label){richText=false};
            var note=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11};
            GUI.Label(new Rect(x,panel.y+34f,inner,22f),savedPilot.pilotName,plain);
            GUI.Label(new Rect(x,panel.y+56f,inner,22f),"Shipboard credits: "+savedPilot.shipCredits.ToString("N0")+" ₵    CGB: "+savedPilot.bankCredits.ToString("N0")+" ₵");
            GUI.Label(new Rect(x,panel.y+78f,inner,22f),"Standing: "+(savedPilot.standingHundredths/100f).ToString("0.00"));
            GUI.Label(new Rect(x,panel.y+100f,inner,22f),"Galaxy: "+savedPilot.starCount+" systems, seed "+savedPilot.galaxySeed);
            GUI.Label(new Rect(x,panel.y+126f,inner,36f),"Starting a new pilot replaces this one.",note);
            float half=(inner-8f)*.5f;
            if(GUI.Button(new Rect(x,panel.y+196f,half,36f),"CONTINUE"))ContinueSavedPilot();
            if(GUI.Button(new Rect(x+half+8f,panel.y+196f,half,36f),"NEW PILOT"))newPilotChosen=true;
            return true;
        }

        private void ContinueSavedPilot()
        {
            PilotSave save=savedPilot;
            galaxySeedText=save.galaxySeed.ToString(CultureInfo.InvariantCulture);
            galaxyStarCount=save.starCount;
            randomSystemSpawn=save.randomSystemSpawn;
            pilotName=save.pilotName;
            playerPortraitIndex=save.portraitIndex;
            savingBlocked=true;
            StartGalaxy();
            if(!galaxyStarted)return;
            // StartGalaxy resets these for a new game, so restore them afterwards.
            marketTime=save.clock;
            playerCredits=save.shipCredits;
            playerBankCredits=save.bankCredits;
            SetFederationStanding(save.standingHundredths/100f);
            SavedWorld world=save.version>=PilotSave.WorldVersion?save.worldState:null;
            if(world!=null)RestoreWorld(world);
            if(save.version>=PilotSave.ShipVersion)RestoreShip(save.shipState);
            if(save.version>=PilotSave.LawVersion&&save.lawState!=null&&worldTraffic!=null)worldTraffic.RestoreLaw(save.lawState);
            if(world!=null)RestoreHackSession(world);
            savingBlocked=false;
            autosaveActive=true;
            nextAutosave=Time.unscaledTime+AutosaveSeconds;
            Log(ShipLog.Category.Systems,"Saved pilot resumed.");
        }

        private void UpdateAutosave()
        {
            if(savingBlocked||!galaxyStarted||galaxy==null||Time.unscaledTime<nextAutosave)return;
            if(autosaveActive)SavePilot();
            else BeginNewPilotSave();
        }

        private void BeginNewPilotSave()
        {
            try
            {
                PilotStore.ArchiveCurrent();
            }
            catch(System.Exception error) when(error is IOException||error is System.UnauthorizedAccessException)
            {
                // Never overwrite the old pilot unless a copy was kept. Try again later.
                ReportSaveFailure(error);
                nextAutosave=Time.unscaledTime+AutosaveSeconds;
                return;
            }
            autosaveActive=true;
            SavePilot();
        }

        private PilotSave CapturePilot()
        {
            return new PilotSave
            {
                version=PilotSave.CurrentVersion,
                galaxySeed=galaxy.GalaxySeed,
                starCount=galaxy.RequestedStarCount,
                randomSystemSpawn=randomSystemSpawn,
                pilotName=pilotName,
                portraitIndex=playerPortraitIndex,
                clock=marketTime,
                shipCredits=playerCredits,
                bankCredits=playerBankCredits,
                standingHundredths=FederationStandingTenths,
                shipState=CaptureShip(),
                lawState=worldTraffic==null?new SavedLaw{iffSystem=-1}:worldTraffic.CaptureLaw(),
                worldState=CaptureWorld()
            };
        }

        private void SavePilot()
        {
            if(!autosaveActive||!galaxyStarted||galaxy==null)return;
            nextAutosave=Time.unscaledTime+AutosaveSeconds;
            try
            {
                PilotStore.Save(CapturePilot());
                saveFailureReported=false;
            }
            catch(System.Exception error) when(error is IOException||error is System.UnauthorizedAccessException)
            {
                ReportSaveFailure(error);
            }
        }

        private void ReportSaveFailure(System.Exception error)
        {
            Debug.LogWarning("UniCom autosave failed: "+error.Message);
            if(!saveFailureReported)Log(ShipLog.Category.Warning,"Autosave failed. Recent progress may be lost.");
            saveFailureReported=true;
        }

        // Also runs when Play mode is stopped in the Unity editor.
        private void OnApplicationQuit()
        {
            SavePilot();
        }
    }
}
