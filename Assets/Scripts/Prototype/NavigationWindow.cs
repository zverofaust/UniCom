using UnityEngine;
namespace UniCom.Prototype {
public sealed partial class SpaceMovementPrototype {
private Vector2? navigationWindowPosition;
private bool navigationWindowMinimized;
private Rect NavigationWindowRect()=>FloatingRect(navigationWindowPosition,new Rect(Screen.width-234,Screen.height-450,220,navigationWindowMinimized?60:164));
private static void DrawReadoutInset(Rect rect){Color old=GUI.color;GUI.color=new Color(.025f,.035f,.048f,1);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;GUI.Box(rect,GUIContent.none);}
private void DrawNavigationWindow(){
Rect p=DragPanel(NavigationWindowRect(),9,ref navigationWindowPosition,70);
DrawNavigationBackground(p);GUI.Box(p,"NAVIGATION");DrawCollapseButton(p,9);
if(GUI.Button(new Rect(p.xMax-64,p.y+5,27,24),navigationWindowMinimized?"+":"-")){navigationWindowPosition=p.position;navigationWindowMinimized=!navigationWindowMinimized;}
DrawReadoutInset(new Rect(p.x+7,p.y+30,p.width-14,navigationWindowMinimized?24:92));
GUI.Label(new Rect(p.x+12,p.y+32,p.width-24,20),string.Format("SPEED: {0:0.0} SU/s",velocity.magnitude));
if(navigationWindowMinimized)return;
GUI.Label(new Rect(p.x+12,p.y+54,p.width-24,20),autopilotActive?"AUTOPILOT ENGAGED":"AUTOPILOT DISENGAGED");
GUI.Label(new Rect(p.x+12,p.y+75,p.width-24,44),"DESTINATION: "+(autopilotActive?(galacticAutopilot&&galacticDestination!=null?galacticDestination.Name:DestinationLabel):"NONE"),new GUIStyle(GUI.skin.label){wordWrap=true});
bool old=GUI.enabled;GUI.enabled=old&&!IsDocked&&!jumpTransitActive;
if(GUI.Button(new Rect(p.x+8,p.yMax-34,p.width-16,27),autopilotActive?"STOP AUTOPILOT":"AUTOPILOT")){if(autopilotActive){galacticAutopilot=false;ToggleAutopilot();}else if(selectedNavigationBody!=null&&selectedNavigationBody.Kind==GalaxyChunkPrototype.BodyKind.Star)PlanGalacticRoute(selectedNavigationBody);else ToggleAutopilot();}
GUI.enabled=old;
}
}}
