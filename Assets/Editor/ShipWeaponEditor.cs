using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UniCom.Prototype;

namespace UniCom.EditorTools
{
    public sealed class ShipWeaponEditor : EditorWindow
    {
        private Sprite[] sprites = Array.Empty<Sprite>();
        private int shipIndex, selected = -1, drag = -2;
        private ShipArmament config;
        private ShipSpriteFx fx;
        private bool fxMode, fxDirty;
        private int fxSelected=-1;
        private int FxCount => fx.contrails.Length+fx.exhausts.Length;
        private Vector2 scroll, pan;
        private float zoom = 1f;
        private bool dirty, preview;
        private static readonly string[] Weapons = Enum.GetNames(typeof(WeaponKind));
        [MenuItem("UniCom/Ship Sprite FX Editor")]
        public static void Open() => GetWindow<ShipWeaponEditor>("Ship Sprite FX Editor");
        private void OnEnable()
        {
            minSize = new Vector2(850, 760);
            ShipCatalogue.Refresh();
            sprites = ShipCatalogue.Sprites().OrderBy(s => s.name).ToArray();
            if (sprites.Length > 0) LoadShip(0);
        }
        private static string ShipId(Sprite sprite) => ShipCatalogue.IdOf(sprite);
        private void LoadShip(int index)
        {
            shipIndex = index;
            string id = ShipId(sprites[index]);
            config = ShipArmament.Load(id) ?? new ShipArmament { shipId = id };
            selected = config.mounts.Length > 0 ? 0 : -1;
            fx=ShipSpriteFx.Load(id); fxDirty=false; fxSelected=-1; drag=-2;
            dirty = false; zoom = 1; pan = Vector2.zero;
        }
        private void OnGUI()
        {
            if (sprites.Length == 0) { EditorGUILayout.HelpBox("No ships found. Each needs a definition file in Resources/ShipDefs/classes and its image in Resources/Ships.", MessageType.Warning); return; }
            int next = EditorGUILayout.Popup("Ship class", shipIndex, sprites.Select(ShipId).ToArray());
            if (next != shipIndex && ConfirmSwitch()) LoadShip(next);
            fxMode=GUILayout.Toolbar(fxMode?1:0,new[]{"Weapons","Sprite FX"})==1;
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if(fxMode) DrawFxToolbar();
            else {
            if (GUILayout.Button("Add mount", EditorStyles.toolbarButton)) AddMount();
            using (new EditorGUI.DisabledScope(selected < 0))
            {
                if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton)) CopyMount(false);
                if (GUILayout.Button("Mirror", EditorStyles.toolbarButton)) CopyMount(true);
                if (GUILayout.Button("Delete", EditorStyles.toolbarButton)) { config.mounts = config.mounts.Where((m,i) => i != selected).ToArray(); selected = config.mounts.Length - 1; dirty = true; }
            }
            }
            if (GUILayout.Button("Previous", EditorStyles.toolbarButton) && shipIndex > 0 && ConfirmSwitch()) LoadShip(shipIndex-1);
            if (GUILayout.Button("Next", EditorStyles.toolbarButton) && shipIndex+1 < sprites.Length && ConfirmSwitch()) LoadShip(shipIndex+1);
            if(!fxMode) preview = GUILayout.Toggle(preview, "Preview aim", EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button((dirty||fxDirty) ? "Save *" : "Save", EditorStyles.toolbarButton)) Save();
            EditorGUILayout.EndHorizontal();
            if(!fxMode){
            EditorGUI.BeginChangeCheck();
            config.magazineCapacity = Mathf.Max(0, EditorGUILayout.FloatField("Magazine capacity", config.magazineCapacity));
            if (EditorGUI.EndChangeCheck()) dirty = true;
            }
            EditorGUILayout.BeginHorizontal();
            Rect area = GUILayoutUtility.GetRect(300, 10000, 300, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawPreview(area);
            EditorGUILayout.BeginVertical(GUILayout.Width(290));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if(fxMode) DrawFxFields(); else {
            for (int i = 0; i < config.mounts.Length; i++)
            {
                var m = config.mounts[i];
                if (GUILayout.Toggle(selected == i, m.id + " | " + m.group + " | " + m.weapon, "Button")) selected = i;
            }
            if (selected >= 0) DrawFields(config.mounts[selected]);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Drag green pivot / yellow muzzle. Scroll to zoom; middle drag to pan. Bow is up.", EditorStyles.miniLabel);
            DrawPerformance();
        }
        private static float MountDps(AuthoredWeaponMount m)
        {
            var d=WeaponDefinition.Get(m.weapon);
            return d.Damage*(m.weapon==WeaponKind.Missile?Mathf.Max(1,m.salvo):1)/Mathf.Max(.001f,d.Reload+d.BeamDuration);
        }
        private float BearingDps(float bearing,float range)
        {
            return config.mounts.Where(m=>WeaponDefinition.Get(m.weapon).Range>=range &&
                Mathf.Abs(Mathf.DeltaAngle(m.bearing,bearing))<=Mathf.Clamp(m.arc,0,360)*.5f).Sum(MountDps);
        }
        private static void Stat(string name,float value,string suffix="")
        {
            EditorGUILayout.LabelField(name,value.ToString("0.##")+suffix);
        }
        private void DrawPerformance()
        {
            var d=ShipDefinition.Resolve(config.shipId);
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Ship performance — factory specifications",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(245));
            Stat("Sublight speed",d.maxSpeed," SU/s");
            Stat("R-Drive (in-system)",d.rdInSystemSpeed," SU/s");
            Stat("R-Drive (interstellar)",d.rdInterstellarMultiplier,"x");
            Stat("Cargo hold",d.cargoCapacity);
            Stat("Module slots",d.auxiliarySlots);
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical(GUILayout.Width(225));
            Stat("Shield integrity",d.shields);
            Stat("Hull integrity",d.hull);
            Stat("Combined durability",d.hull+d.shields);
            Stat("Total installed DPS",config.mounts.Sum(MountDps));
            Stat("Omnidirectional DPS",config.mounts.Where(m=>m.arc>=360f).Sum(MountDps));
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            Stat("Forward DPS",BearingDps(0,0));
            Stat("Port DPS",BearingDps(-90,0));
            Stat("Starboard DPS",BearingDps(90,0));
            Stat("Rear DPS",BearingDps(180,0));
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Directional DPS by target distance (SU)",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Distance",EditorStyles.miniBoldLabel,GUILayout.Width(85));
            foreach(string heading in new[]{"Forward","Port","Starboard","Rear","360° only"})
                GUILayout.Label(heading,EditorStyles.miniBoldLabel,GUILayout.ExpandWidth(true));
            EditorGUILayout.EndHorizontal();
            foreach(float range in new float[]{50,80,100,120,150,220,260,320,400})
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(range.ToString("0"),GUILayout.Width(85));
                foreach(float bearing in new float[]{0,-90,90,180})
                    GUILayout.Label(BearingDps(bearing,range).ToString("0.0"),GUILayout.ExpandWidth(true));
                GUILayout.Label(config.mounts.Where(m=>m.arc>=360f&&WeaponDefinition.Get(m.weapon).Range>=range).Sum(MountDps).ToString("0.0"),GUILayout.ExpandWidth(true));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("Nominal autonomous DPS at 1x power; cardinal bearings, ideal hits, beam time included. Mount offsets and interception excluded.",EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }
        private bool ConfirmSwitch() => !(dirty||fxDirty) || EditorUtility.DisplayDialog("Unsaved ship configuration", "Discard unsaved changes?", "Discard", "Cancel");
        private int NextId() => config.mounts.Length == 0 ? 1 : config.mounts.Max(m => m.id) + 1;
        private void AddMount()
        {
            var m = new AuthoredWeaponMount { id = NextId() };
            m.flares = new[] { new Vector3(0, .7f, 0) }; m.pivot = m.flares[0];
            config.mounts = config.mounts.Concat(new[] { m }).ToArray(); selected = config.mounts.Length - 1; dirty = true;
        }
        private void CopyMount(bool mirror)
        {
            var m = JsonUtility.FromJson<AuthoredWeaponMount>(JsonUtility.ToJson(config.mounts[selected]));
            m.id = NextId();
            if (mirror)
            {
                m.pivot.x = -m.pivot.x; m.bearing = -m.bearing;
                for (int i = 0; i < m.flares.Length; i++) m.flares[i].x = -m.flares[i].x;
            }
            config.mounts = config.mounts.Concat(new[] { m }).ToArray(); selected = config.mounts.Length - 1; dirty = true;
        }
        private void DrawFields(AuthoredWeaponMount m)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Mount " + m.id, EditorStyles.boldLabel);
            m.weapon = (WeaponKind)EditorGUILayout.Popup("Weapon", (int)m.weapon, Weapons);
            m.group = (WeaponGroup)EditorGUILayout.EnumPopup("Weapon group", m.group);
            
            m.bearing = EditorGUILayout.Slider("Neutral bearing", m.bearing, -180, 180);
            m.arc = EditorGUILayout.Slider("Arc", m.arc, 0, 360);
            m.traverse = Mathf.Max(0, EditorGUILayout.FloatField("Traverse (deg/s)", m.traverse));
            m.usePivot = EditorGUILayout.Toggle("Aiming pivot", m.usePivot);
            if (m.usePivot) m.pivot = EditorGUILayout.Vector3Field("Pivot (local)", m.pivot);
            m.alternating = EditorGUILayout.Toggle("Alternate muzzles", m.alternating);
            if (m.weapon == WeaponKind.Missile)
            {
                m.salvo = EditorGUILayout.IntSlider("Salvo size", m.salvo, 1, 100);
                m.salvoInterval = Mathf.Max(0, EditorGUILayout.FloatField("Salvo interval", m.salvoInterval));
            }
            for (int i = 0; i < m.flares.Length; i++)
            {
                EditorGUILayout.BeginHorizontal();
                m.flares[i] = EditorGUILayout.Vector3Field("Flare " + (i+1), m.flares[i]);
                if (m.flares.Length > 1 && GUILayout.Button("-", GUILayout.Width(22))) { int remove = i; m.flares = m.flares.Where((v,j) => j != remove).ToArray(); dirty = true; EditorGUILayout.EndHorizontal(); break; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Add firing point")) { m.flares = m.flares.Concat(new[] { m.flares.Last() + Vector3.right * .15f }).ToArray(); dirty = true; }
            if (EditorGUI.EndChangeCheck()) { dirty = true; Repaint(); }
        }
        private void DrawPreview(Rect area)
        {
            EditorGUI.DrawRect(area, new Color(.07f,.10f,.13f));
            var sprite = sprites[shipIndex];
            float length = ShipDefinition.Resolve(config.shipId).visualLength;
            float aspect = sprite.rect.width / sprite.rect.height;
            float h = Mathf.Min(area.height * .78f, area.width * .78f / aspect) * zoom;
            float scale = h / Mathf.Max(.01f,length);
            Vector2 center = area.center + pan;
            Vector2 Point(Vector3 v) => center + new Vector2(v.x,-v.z)*scale;
            Vector3 Local(Vector2 p, float y) => new Vector3((p.x-center.x)/scale,y,(center.y-p.y)/scale);
            var e = Event.current;
            if (area.Contains(e.mousePosition) && e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y*.08f), .3f, 8f); e.Use(); Repaint(); }
            if (area.Contains(e.mousePosition) && e.type == EventType.MouseDrag && e.button == 2) { pan += e.delta; e.Use(); Repaint(); }
            GUI.BeginGroup(area);
            Rect image = new Rect(center.x-area.x-h*aspect/2, center.y-area.y-h/2, h*aspect,h);
            Rect tr = sprite.textureRect;
            GUI.DrawTextureWithTexCoords(image,sprite.texture,new Rect(tr.x/sprite.texture.width,tr.y/sprite.texture.height,tr.width/sprite.texture.width,tr.height/sprite.texture.height));
            GUI.EndGroup();
            if(fxMode){ DrawFxPreview(area,center,scale); return; }
            Handles.BeginGUI();
            for (int i=0;i<config.mounts.Length;i++)
            {
                var m=config.mounts[i]; Vector2 p=Point(m.usePivot?m.pivot:m.flares[0]);
                Handles.color = i==selected ? new Color(.3f,.9f,.7f) : new Color(.3f,.6f,.8f,.55f);
                float radius=Mathf.Min(area.width,area.height)*.22f;
                Vector3[] points=new Vector3[35]; points[0]=p; points[34]=p;
                for(int j=0;j<=32;j++){float a=(m.bearing-m.arc/2+m.arc*j/32)*Mathf.Deg2Rad;points[j+1]=p+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*radius;}
                Handles.DrawAAPolyLine(2,points);
                if(m.usePivot) Handles.DrawSolidDisc(p,Vector3.forward,5);
                Handles.Label(p+new Vector2(7,5),m.id.ToString());
                for(int j=0;j<m.flares.Length;j++)
                {
                    Vector3 f=m.flares[j];
                    if(preview && m.usePivot)
                    {
                        Vector2 d=e.mousePosition-p;
                        float a=Mathf.Atan2(d.x,-d.y)*Mathf.Rad2Deg;
                        f=m.pivot+Quaternion.Euler(0,Mathf.Clamp(Mathf.DeltaAngle(m.bearing,a),-m.arc/2,m.arc/2),0)*(f-m.pivot);
                    }
                    Vector2 q=Point(f); Handles.color=Color.yellow; Handles.DrawLine(p,q); Handles.DrawSolidDisc(q,Vector3.forward,4);
                }
            }
            Handles.EndGUI();
            if (!preview && area.Contains(e.mousePosition) && e.type==EventType.MouseDown && e.button==0)
            {
                float best=12; drag=-2;
                for(int i=0;i<config.mounts.Length;i++)
                {
                    var m=config.mounts[i];
                    if(m.usePivot && Vector2.Distance(e.mousePosition,Point(m.pivot))<best){best=Vector2.Distance(e.mousePosition,Point(m.pivot));selected=i;drag=-1;}
                    for(int j=0;j<m.flares.Length;j++) if(Vector2.Distance(e.mousePosition,Point(m.flares[j]))<=best){best=Vector2.Distance(e.mousePosition,Point(m.flares[j]));selected=i;drag=j;}
                }
                if(drag!=-2){e.Use();Repaint();}
            }
            if(drag!=-2 && selected>=0 && e.type==EventType.MouseDrag && e.button==0)
            {
                var m=config.mounts[selected];
                if(drag==-1) m.pivot=Local(e.mousePosition,m.pivot.y);
                else m.flares[drag]=Local(e.mousePosition,m.flares[drag].y);
                dirty=true;e.Use();Repaint();
            }
            if(e.rawType==EventType.MouseUp) drag=-2;
            if(preview) Repaint();
        }
        private void DrawFxToolbar()
        {
            float z=-ShipDefinition.Resolve(fx.shipId).visualLength*.4f;
            if(GUILayout.Button("Add contrail",EditorStyles.toolbarButton)){fx.contrails=fx.contrails.Concat(new[]{new Vector3(0,.35f,z)}).ToArray();fxSelected=fx.contrails.Length-1;fxDirty=true;}
            if(GUILayout.Button("Add engine exhaust",EditorStyles.toolbarButton)){fx.exhausts=fx.exhausts.Concat(new[]{new EngineExhaust{position=new Vector3(0,.45f,z)}}).ToArray();fxSelected=FxCount-1;fxDirty=true;}
            using(new EditorGUI.DisabledScope(fxSelected<0||fxSelected>=FxCount))
            {
                if(GUILayout.Button("Duplicate",EditorStyles.toolbarButton)){
                    if(fxSelected<fx.contrails.Length){
                        var p=fx.contrails[fxSelected];p.x+=.15f;
                        fx.contrails=fx.contrails.Concat(new[]{p}).ToArray();fxSelected=fx.contrails.Length-1;
                    } else {
                        var ex=JsonUtility.FromJson<EngineExhaust>(JsonUtility.ToJson(fx.exhausts[fxSelected-fx.contrails.Length]));
                        ex.position.x+=.15f;
                        fx.exhausts=fx.exhausts.Concat(new[]{ex}).ToArray();fxSelected=FxCount-1;
                    }
                    fxDirty=true;Repaint();
                }
                if(GUILayout.Button("Mirror",EditorStyles.toolbarButton)){
                    if(fxSelected<fx.contrails.Length){var p=fx.contrails[fxSelected];p.x=-p.x;fx.contrails=fx.contrails.Concat(new[]{p}).ToArray();fxSelected=fx.contrails.Length-1;}
                    else {var ex=JsonUtility.FromJson<EngineExhaust>(JsonUtility.ToJson(fx.exhausts[fxSelected-fx.contrails.Length]));ex.position.x=-ex.position.x;fx.exhausts=fx.exhausts.Concat(new[]{ex}).ToArray();fxSelected=FxCount-1;}fxDirty=true;
                }
                if(GUILayout.Button("Delete",EditorStyles.toolbarButton)){
                    if(fxSelected<fx.contrails.Length)fx.contrails=fx.contrails.Where((v,i)=>i!=fxSelected).ToArray();
                    else fx.exhausts=fx.exhausts.Where((v,i)=>i!=fxSelected-fx.contrails.Length).ToArray();
                    fxSelected=-1;fxDirty=true;
                }
            }
        }
        private void DrawFxFields()
        {
            for(int i=0;i<FxCount;i++)if(GUILayout.Toggle(fxSelected==i,i<fx.contrails.Length?"Contrail "+(i+1):"Engine exhaust "+(i-fx.contrails.Length+1),"Button"))fxSelected=i;
            if(fxSelected<0||fxSelected>=FxCount)return;
            EditorGUI.BeginChangeCheck();
            if(fxSelected<fx.contrails.Length)fx.contrails[fxSelected]=EditorGUILayout.Vector3Field("Position",fx.contrails[fxSelected]);
            else {var ex=fx.exhausts[fxSelected-fx.contrails.Length];ex.position=EditorGUILayout.Vector3Field("Position",ex.position);ex.width=EditorGUILayout.Slider("Width",ex.width,.01f,Mathf.Max(ShipDefinition.Resolve(fx.shipId).visualLength,ex.width));ex.length=EditorGUILayout.Slider("Length",ex.length,.01f,Mathf.Max(ShipDefinition.Resolve(fx.shipId).visualLength*2f,ex.length));ex.color=EditorGUILayout.ColorField("Exhaust hue",ex.color);}
            if(EditorGUI.EndChangeCheck()){fxDirty=true;Repaint();}
        }
        private void DrawFxPreview(Rect area,Vector2 center,float scale)
        {
            Vector2 Point(Vector3 p)=>center+new Vector2(p.x,-p.z)*scale;
            Vector3 Get(int i)=>i<fx.contrails.Length?fx.contrails[i]:fx.exhausts[i-fx.contrails.Length].position;
            var e=Event.current;
            Handles.BeginGUI();
            for(int i=0;i<FxCount;i++){
                Vector2 p=Point(Get(i));
                if(i<fx.contrails.Length){Handles.color=new Color(.65f,.8f,.9f,.7f);Handles.DrawAAPolyLine(3,p,p+Vector2.down*45);}
                else {var ex=fx.exhausts[i-fx.contrails.Length];float w=ex.width*scale*.52f,l=ex.length*scale;Handles.color=ex.color;Handles.DrawAAConvexPolygon(p+Vector2.left*w*.55f,p+Vector2.right*w*.55f,p+new Vector2(w,-l*.3f),p+Vector2.up*l,p+new Vector2(-w,-l*.3f));}
                Handles.color=i==fxSelected?Color.white:Color.cyan;Handles.DrawSolidDisc(p,Vector3.forward,4);Handles.Label(p+new Vector2(7,5),i<fx.contrails.Length?"C"+(i+1):"E"+(i-fx.contrails.Length+1));
            }
            Handles.EndGUI();
            if(area.Contains(e.mousePosition)&&e.type==EventType.MouseDown&&e.button==0){float best=12;drag=-2;for(int i=0;i<FxCount;i++){float d=Vector2.Distance(e.mousePosition,Point(Get(i)));if(d<best){best=d;fxSelected=i;drag=-3;}}if(drag==-3){e.Use();Repaint();}}
            if(drag==-3&&fxSelected>=0&&fxSelected<FxCount&&e.type==EventType.MouseDrag&&e.button==0){var p=Get(fxSelected);p.x=(e.mousePosition.x-center.x)/scale;p.z=(center.y-e.mousePosition.y)/scale;if(fxSelected<fx.contrails.Length)fx.contrails[fxSelected]=p;else fx.exhausts[fxSelected-fx.contrails.Length].position=p;fxDirty=true;e.Use();Repaint();}
            if(e.rawType==EventType.MouseUp)drag=-2;
        }
        private void Save()
        {
            if (dirty)
            {
                config.orientationVersion = 1;
                SaveBlock(config.shipId, "armament", JsonUtility.ToJson(config, true));
            }
            if (fxDirty) SaveBlock(fx.shipId, "spriteFx", JsonUtility.ToJson(fx, true));
            AssetDatabase.Refresh();
            dirty = false;
            fxDirty = false;
        }
        // Writes one block into the ship's definition file and leaves everything else in it as it was.
        private static void SaveBlock(string shipId, string key, string json)
        {
            string path = "Assets/Resources/" + ShipCatalogue.DefinitionFolder + "/" + shipId + ".json";
            // The file's name already says which ship this is.
            json = System.Text.RegularExpressions.Regex.Replace(json, "\\s*\"shipId\": \"[^\"]*\",", "");
            File.WriteAllText(path, ShipFileText.WithBlock(File.ReadAllText(path), key, json));
        }
    }
}
