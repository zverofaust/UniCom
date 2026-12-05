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
        private SaveProblem saveProblem;
        private bool savedShipMissing;
        private string savedPilotError="";
        private bool newPilotChosen;
        private bool autosaveActive;
        private float nextAutosave;
        private bool saveFailureReported;
        // Stays set if resuming fails part way, so a half-restored pilot never overwrites the save.
        private bool savingBlocked;
        private string galaxyFingerprint;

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

        // Shown before galaxy setup when a save file exists. Returns false when setup should be drawn.
        private bool DrawSavedPilotPrompt()
        {
            if(!savedPilotChecked)CheckSavedPilot();
            bool nothingToShow=savedPilot==null&&saveProblem==SaveProblem.None;
            if(nothingToShow||newPilotChosen)return false;
            float width=Mathf.Min(480f,Screen.width-24f);
            var panel=new Rect((Screen.width-width)*.5f,Mathf.Max(12f,(Screen.height-290f)*.5f),width,290f);
            GUI.Box(panel,"UNICOM | SAVED PILOT");
            float x=panel.x+18f;
            float inner=width-36f;
            var note=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11};
            if(savedPilot!=null)DrawSavedPilotSummary(x,panel.y,inner);
            GUI.Label(new Rect(x,panel.y+126f,inner,102f),SavedPilotNote(),note);
            float half=(inner-8f)*.5f;
            bool canContinue=savedPilot!=null&&!savedShipMissing;
            bool previousEnabled=GUI.enabled;
            GUI.enabled=previousEnabled&&canContinue;
            if(GUI.Button(new Rect(x,panel.y+236f,half,36f),"CONTINUE"))ContinueSavedPilot();
            GUI.enabled=previousEnabled;
            if(GUI.Button(new Rect(x+half+8f,panel.y+236f,half,36f),"NEW PILOT"))ChooseNewPilot();
            return true;
        }

        private void CheckSavedPilot()
        {
            savedPilotChecked=true;
            savedPilot=PilotStore.Load();
            saveProblem=PilotStore.FindProblem();
            savedShipMissing=savedPilot!=null&&!SavedShipAvailable(savedPilot);
            Debug.Log("UniCom save folder: "+Application.persistentDataPath);
            if(saveProblem!=SaveProblem.None)Debug.LogWarning("UniCom: the latest save file could not be used ("+saveProblem+").");
            if(savedShipMissing)Debug.LogWarning("UniCom: saved ship '"+savedPilot.shipState.shipId+"' is not available.");
        }

        private void DrawSavedPilotSummary(float x,float top,float inner)
        {
            var plain=new GUIStyle(GUI.skin.label){richText=false};
            GUI.Label(new Rect(x,top+34f,inner,22f),savedPilot.pilotName,plain);
            GUI.Label(new Rect(x,top+56f,inner,22f),"Shipboard credits: "+savedPilot.shipCredits.ToString("N0")+" ₵    CGB: "+savedPilot.bankCredits.ToString("N0")+" ₵");
            GUI.Label(new Rect(x,top+78f,inner,22f),"Standing: "+(savedPilot.standingHundredths/100f).ToString("0.00"));
            GUI.Label(new Rect(x,top+100f,inner,22f),"Galaxy: "+savedPilot.starCount+" systems, seed "+savedPilot.galaxySeed);
        }

        private string SavedPilotNote()
        {
            if(savedPilotError.Length>0)return savedPilotError;
            string leaveAlone=" Close the game now to leave your save files exactly as they are.";
            if(savedShipMissing)
            {
                return "This pilot's ship ("+savedPilot.shipState.shipId+") is not available in this version of the game, so it cannot be continued. "
                    +"NEW PILOT keeps a copy of this pilot first."+leaveAlone;
            }
            if(saveProblem==SaveProblem.None)return "Starting a new pilot replaces this one.";
            string reason=saveProblem==SaveProblem.NewerVersion
                ?"The latest save was made by a newer version of UniCom, so this version cannot open it."
                :"The latest save file is damaged and could not be read.";
            string choice=savedPilot!=null?" The pilot shown above is an earlier copy.":"";
            return reason+choice+" The file is copied aside before anything new is written."+leaveAlone;
        }

        private void ChooseNewPilot()
        {
            if(savedShipMissing&&!TryKeepSavedPilot(out string failure))
            {
                savedPilotError="A copy of this pilot could not be made, so nothing has been changed. "+failure;
                return;
            }
            newPilotChosen=true;
        }

        private bool TryKeepSavedPilot(out string failure)
        {
            failure="";
            try
            {
                PilotStore.KeepCurrent();
                return true;
            }
            catch(System.Exception error) when(error is IOException||error is System.UnauthorizedAccessException)
            {
                Debug.LogWarning("UniCom: could not keep a copy of the saved pilot: "+error.Message);
                failure=error.Message;
                return false;
            }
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
            galaxyFingerprint=FingerprintGalaxy();
            bool galaxyChanged=!GalaxyFingerprint.Matches(save.galaxyFingerprint,galaxyFingerprint);
            // Keep the old save before anything restored into a different galaxy can replace it.
            bool safeToSave=!galaxyChanged||TryKeepSavedPilot(out _);
            // StartGalaxy resets these for a new game, so restore them afterwards.
            marketTime=save.clock;
            playerCredits=save.shipCredits;
            playerBankCredits=save.bankCredits;
            payFromBank=save.payFromBank;
            SetFederationStanding(save.standingHundredths/100f);
            SavedWorld world=save.version>=PilotSave.WorldVersion?save.worldState:null;
            if(world!=null)RestoreWorld(world);
            if(save.version>=PilotSave.ShipVersion)RestoreShip(save.shipState);
            if(save.version>=PilotSave.LawVersion&&save.lawState!=null&&worldTraffic!=null)worldTraffic.RestoreLaw(save.lawState);
            if(world!=null)RestoreHackSession(world);
            if(save.version>=PilotSave.MissionVersion&&save.missionState!=null)RestoreMissions(save.missionState);
            RestoreEarnings(save.earningsState);
            savingBlocked=!safeToSave;
            autosaveActive=safeToSave;
            nextAutosave=Time.unscaledTime+AutosaveSeconds;
            Log(ShipLog.Category.Systems,"Saved pilot resumed.");
            if(galaxyChanged)ReportChangedGalaxy(safeToSave);
        }

        private void ReportChangedGalaxy(bool copyKept)
        {
            string outcome=copyKept
                ?"A copy of the old save was kept."
                :"A copy could not be made, so autosave is off for this session.";
            string message="The galaxy has changed since this pilot was saved. Position, discoveries or station records may be wrong. "+outcome;
            Debug.LogWarning("UniCom: "+message);
            Log(ShipLog.Category.Warning,message);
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
                payFromBank=payFromBank,
                standingHundredths=FederationStandingTenths,
                shipState=CaptureShip(),
                lawState=worldTraffic==null?new SavedLaw{iffSystem=-1}:worldTraffic.CaptureLaw(),
                worldState=CaptureWorld(),
                missionState=CaptureMissions(),
                earningsState=CaptureEarnings(),
                galaxyFingerprint=galaxyFingerprint??(galaxyFingerprint=FingerprintGalaxy())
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
