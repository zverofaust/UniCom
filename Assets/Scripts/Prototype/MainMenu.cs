using UnityEngine;

namespace UniCom.Prototype
{
    // The first screen: Continue / New Game / Exit, then the New Galaxy Options panel (#69).
    // Art is in Assets/Resources/MainMenu; the font is Assets/Resources/Fonts/Handjet.
    public sealed partial class SpaceMovementPrototype
    {
        // Update this after every work session.
        private const string GameVersion="0.0.1";
        private enum MenuScreen{Title,NewGalaxy}
        private MenuScreen menuScreen;
        private Texture2D menuBackground,menuOptionsPanel,menuStartButton;
        private Font menuFont;
        private bool menuAssetsLoaded;
        private static readonly Color MenuColour=new Color32(0xaf,0xcc,0xc4,255);
        // The options panel and START art are drawn at their file size when the screen is 768 tall.
        private const float MenuReferenceHeight=768f;

        private void LoadMenuAssets()
        {
            if(menuAssetsLoaded)return;
            menuAssetsLoaded=true;
            menuBackground=Resources.Load<Texture2D>("MainMenu/MainMenu");
            menuOptionsPanel=Resources.Load<Texture2D>("MainMenu/NewGalaxyOptions");
            menuStartButton=Resources.Load<Texture2D>("MainMenu/Start");
            menuFont=Resources.Load<Font>("Fonts/Handjet");
        }

        private GUIStyle MenuStyle(int size,TextAnchor anchor)
        {
            var style=new GUIStyle(GUI.skin.label){font=menuFont,fontSize=size,alignment=anchor,richText=false,wordWrap=false,padding=new RectOffset(0,0,0,0)};
            style.normal.textColor=MenuColour;
            style.hover.textColor=Color.white;
            style.active.textColor=Color.white;
            style.focused.textColor=Color.white;
            style.onNormal.textColor=Color.white;
            style.onHover.textColor=Color.white;
            return style;
        }

        // A clickable word that goes white under the mouse. Returns true when clicked.
        private bool MenuLink(Rect rect,string text,GUIStyle style)
        {
            bool hover=GUI.enabled&&rect.Contains(Event.current.mousePosition);
            var look=new GUIStyle(style);
            look.normal.textColor=hover?Color.white:style.normal.textColor;
            bool edgeAligned=style.alignment==TextAnchor.MiddleLeft||style.alignment==TextAnchor.MiddleRight;
            GUI.Label(rect,hover&&!edgeAligned?Bracketed(text):text,look);
            // Left or right aligned text must not move, so its brackets go just outside it.
            if(hover&&edgeAligned)DrawEdgeBrackets(rect,text,style);
            return GUI.enabled&&GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        private void DrawEdgeBrackets(Rect rect,string text,GUIStyle style)
        {
            float textWidth=style.CalcSize(new GUIContent(text)).x;
            float bracketWidth=style.CalcSize(new GUIContent("[")).x+2f;
            float left=style.alignment==TextAnchor.MiddleLeft?rect.x:rect.xMax-textWidth;
            var bracket=new GUIStyle(style);
            bracket.normal.textColor=Color.white;
            bracket.alignment=TextAnchor.MiddleRight;
            GUI.Label(new Rect(left-bracketWidth,rect.y,bracketWidth,rect.height),"[",bracket);
            bracket.alignment=TextAnchor.MiddleLeft;
            GUI.Label(new Rect(left+textWidth,rect.y,bracketWidth,rect.height),"]",bracket);
        }

        // Square brackets appear around moused-over text, on each line.
        private static string Bracketed(string text)
        {
            var lines=text.Split('\n');
            for(int i=0;i<lines.Length;i++)lines[i]="["+lines[i]+"]";
            return string.Join("\n",lines);
        }

        // A choice that stays white while it is the selected one.
        private bool MenuChoice(Rect rect,string text,bool selected,GUIStyle style)
        {
            var look=new GUIStyle(style);
            bool hover=rect.Contains(Event.current.mousePosition);
            look.normal.textColor=selected||hover?Color.white:style.normal.textColor;
            GUI.Label(rect,hover||selected?Bracketed(text):text,look);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        private void DrawMainMenu()
        {
            LoadMenuAssets();
            if(!savedPilotChecked)CheckSavedPilot();
            GUI.color=Color.white;
            float s=Screen.height/MenuReferenceHeight;
            if(menuBackground!=null)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),menuBackground,ScaleMode.ScaleAndCrop,false);
            else GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
            float centreX=Screen.width*.5f;
            float centreY=Screen.height*.77f;
            if(menuScreen==MenuScreen.Title)DrawMenuTitleOptions(centreX,centreY,s);
            else DrawMenuNewGalaxy(centreX,centreY,s);
            var footer=MenuStyle(Mathf.RoundToInt(18f*s),TextAnchor.MiddleCenter);
            float lineHeight=22f*s;
            GUI.Label(new Rect(0,Screen.height-2f*lineHeight-8f*s,Screen.width,lineHeight),"VERSION "+GameVersion+" | PRE-ALPHA PLAYTEST RELEASE",footer);
            GUI.Label(new Rect(0,Screen.height-lineHeight-8f*s,Screen.width,lineHeight),"(C) 2607 ZVEROFAUST PRODUCTIONS",footer);
        }

        private void DrawMenuTitleOptions(float centreX,float centreY,float s)
        {
            var style=MenuStyle(Mathf.RoundToInt(34f*s),TextAnchor.MiddleCenter);
            float width=360f*s,height=44f*s;
            float top=centreY-height*1.5f;
            bool canContinue=savedPilot!=null&&!savedShipMissing;
            bool previous=GUI.enabled;
            GUI.enabled=previous&&canContinue;
            // Greyed out when there is nothing to continue.
            if(!canContinue)GUI.color=new Color(1,1,1,.35f);
            if(MenuLink(new Rect(centreX-width*.5f,top,width,height),"Continue",style))ContinueSavedPilot();
            GUI.color=Color.white;
            GUI.enabled=previous;
            if(MenuLink(new Rect(centreX-width*.5f,top+height,width,height),"New Game",style))
            {
                if(ChooseNewPilot())
                {
                    if(string.IsNullOrEmpty(galaxySeedText))RandomizeGalaxySeed();
                    menuScreen=MenuScreen.NewGalaxy;
                }
            }
            if(MenuLink(new Rect(centreX-width*.5f,top+height*2f,width,height),"Exit",style))ExitGame();
            string note=savedPilotError.Length>0?savedPilotError:saveProblem!=SaveProblem.None||savedShipMissing?SavedPilotNote():"";
            if(note.Length>0)
            {
                var small=MenuStyle(Mathf.RoundToInt(16f*s),TextAnchor.UpperCenter);
                small.wordWrap=true;
                GUI.Label(new Rect(centreX-300f*s,top+height*3f+4f*s,600f*s,60f*s),note,small);
            }
        }

        private static void ExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        private void DrawMenuNewGalaxy(float centreX,float centreY,float s)
        {
            float panelWidth=(menuOptionsPanel!=null?menuOptionsPanel.width:720f)*s;
            float panelHeight=(menuOptionsPanel!=null?menuOptionsPanel.height:191f)*s;
            var panel=new Rect(centreX-panelWidth*.5f,centreY-panelHeight*.5f,panelWidth,panelHeight);
            if(menuOptionsPanel!=null)GUI.DrawTexture(panel,menuOptionsPanel);
            // Positions below are in pixels of NewGalaxyOptions.png.
            Rect P(float x,float y,float w,float h)=>new Rect(panel.x+x*s,panel.y+y*s,w*s,h*s);
            int size=Mathf.RoundToInt(22f*s);
            var label=MenuStyle(size,TextAnchor.MiddleLeft);
            var centred=MenuStyle(size,TextAnchor.MiddleCenter);
            var small=MenuStyle(Mathf.RoundToInt(15f*s),TextAnchor.MiddleLeft);

            // Portrait selector, left.
            EnsurePlayerPortraits();
            var portraitRect=P(52f,14f,100f,100f);
            var portraitTexture=SelectedPlayerPortrait;
            GUI.DrawTexture(portraitRect,Texture2D.blackTexture);
            if(portraitTexture!=null)GUI.DrawTexture(portraitRect,portraitTexture,ScaleMode.ScaleToFit,true);
            // Outline in the same colour and weight as the panel's own frame.
            float edge=Mathf.Max(1f,2f*s);
            var outline=new Rect(portraitRect.x-edge,portraitRect.y-edge,portraitRect.width+2f*edge,portraitRect.height+2f*edge);
            GUI.color=MenuColour;
            GUI.DrawTexture(new Rect(outline.x,outline.y,outline.width,edge),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.x,outline.yMax-edge,outline.width,edge),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.x,outline.y,edge,outline.height),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.xMax-edge,outline.y,edge,outline.height),Texture2D.whiteTexture);
            GUI.color=Color.white;
            bool many=playerPortraits.Length>1;
            bool previous=GUI.enabled;
            GUI.enabled=previous&&many;
            if(MenuLink(P(40f,124f,34f,30f),"<",centred))CyclePlayerPortrait(-1);
            if(MenuLink(P(130f,124f,34f,30f),">",centred))CyclePlayerPortrait(1);
            GUI.enabled=previous;
            string number=playerPortraits.Length>0?(playerPortraitIndex+1).ToString("00"):"00";
            GUI.Label(P(74f,124f,56f,30f),number,centred);

            // NAME and SEED sit inside the two boxes drawn on the panel.
            var field=MenuStyle(size,TextAnchor.MiddleLeft);
            field.normal.background=null;field.focused.background=null;field.hover.background=null;field.active.background=null;
            field.clipping=TextClipping.Clip;
            GUI.Label(P(217f,13f,52f,24f),"NAME:",label);
            GUI.SetNextControlName("PilotName");
            pilotName=NormalizePilotName(GUI.TextField(P(272f,13f,164f,24f),pilotName??"",PilotNameMaxLength,field));
            GUI.Label(P(519f,13f,48f,24f),"SEED:",label);
            GUI.SetNextControlName("GalaxySeed");
            galaxySeedText=GUI.TextField(P(570f,13f,130f,24f),galaxySeedText??"",field);
            if(MenuLink(P(217f,40f,100f,16f),"RANDOMIZE",small)){GUI.FocusControl(null);RandomizePilotName();}
            if(MenuLink(P(519f,40f,100f,16f),"RANDOMIZE",small)){GUI.FocusControl(null);RandomizeGalaxySeed();}

            // STARS and SPAWN choices.
            GUI.Label(P(217f,70f,70f,44f),"STARS:",label);
            string[] names={"SMALL","RECOMMENDED","LARGE"};
            for(int i=0;i<GalaxyStarPresets.Length;i++)
            {
                var rect=P(292f+i*142f,66f,140f,52f);
                string text=GalaxyStarPresets[i]+"\n"+names[i];
                if(MenuChoice(rect,text,galaxyStarCount==GalaxyStarPresets[i],centred))galaxyStarCount=GalaxyStarPresets[i];
            }
            GUI.Label(P(217f,128f,70f,40f),"SPAWN:",label);
            if(MenuChoice(P(292f,128f,200f,32f),"SECTOR 001",!randomSystemSpawn,centred))randomSystemSpawn=false;
            if(MenuChoice(P(500f,128f,200f,32f),"RANDOM",randomSystemSpawn,centred))randomSystemSpawn=true;

            if(!string.IsNullOrEmpty(galaxySeedError))
                GUI.Label(P(217f,166f,400f,20f),galaxySeedError,small);
            // BACK returns to the title screen.
            var back=MenuStyle(Mathf.RoundToInt(20f*s),TextAnchor.MiddleRight);
            if(MenuLink(P(610f,162f,96f,24f),"BACK",back))menuScreen=MenuScreen.Title;

            // START, to the right of the panel.
            float startSide=(menuStartButton!=null?menuStartButton.width:139f)*s;
            var startRect=new Rect(panel.xMax+10f*s,panel.center.y-startSide*.5f,startSide,startSide);
            if(menuStartButton!=null)GUI.DrawTexture(startRect,menuStartButton);
            if(MenuLink(startRect,"START",MenuStyle(Mathf.RoundToInt(30f*s),TextAnchor.MiddleCenter)))StartGalaxy();
        }
    }
}
