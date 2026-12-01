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
        private Vector2 scroll, pan;
        private float zoom = 1f;
        private bool dirty, preview;
        private static readonly string[] Weapons = Enum.GetNames(typeof(WeaponKind));
        [MenuItem("UniCom/Ship Weapon Editor")]
        public static void Open() => GetWindow<ShipWeaponEditor>("Ship Weapon Editor");
        private void OnEnable()
        {
            minSize = new Vector2(720, 480);
            sprites = Resources.LoadAll<Sprite>("Ships").Where(s => s.name.StartsWith("ship_")).OrderBy(s => s.name).ToArray();
            if (sprites.Length > 0) LoadShip(0);
        }
        private static string ShipId(Sprite sprite) => ShipDefinition.Resolve(sprite.name.Substring(5)).id;
        private void LoadShip(int index)
        {
            shipIndex = index;
            string id = ShipId(sprites[index]);
            config = ShipArmament.Load(id) ?? new ShipArmament { shipId = id };
            selected = config.mounts.Length > 0 ? 0 : -1;
            dirty = false; zoom = 1; pan = Vector2.zero;
        }
        private void OnGUI()
        {
            if (sprites.Length == 0) { EditorGUILayout.HelpBox("No ship sprites found in Resources/Ships.", MessageType.Warning); return; }
            int next = EditorGUILayout.Popup("Ship class", shipIndex, sprites.Select(ShipId).ToArray());
            if (next != shipIndex && (!dirty || EditorUtility.DisplayDialog("Unsaved armament", "Discard unsaved changes?", "Discard", "Cancel"))) LoadShip(next);
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Add mount", EditorStyles.toolbarButton)) AddMount();
            using (new EditorGUI.DisabledScope(selected < 0))
            {
                if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton)) CopyMount(false);
                if (GUILayout.Button("Mirror", EditorStyles.toolbarButton)) CopyMount(true);
                if (GUILayout.Button("Delete", EditorStyles.toolbarButton)) { config.mounts = config.mounts.Where((m,i) => i != selected).ToArray(); selected = config.mounts.Length - 1; dirty = true; }
            }
            if (GUILayout.Button("Previous", EditorStyles.toolbarButton) && shipIndex > 0 && ConfirmSwitch()) LoadShip(shipIndex-1);
            if (GUILayout.Button("Next", EditorStyles.toolbarButton) && shipIndex+1 < sprites.Length && ConfirmSwitch()) LoadShip(shipIndex+1);
            preview = GUILayout.Toggle(preview, "Preview aim", EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(dirty ? "Save *" : "Save", EditorStyles.toolbarButton)) Save();
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            config.magazineCapacity = Mathf.Max(0, EditorGUILayout.FloatField("Magazine capacity", config.magazineCapacity));
            if (EditorGUI.EndChangeCheck()) dirty = true;
            EditorGUILayout.BeginHorizontal();
            Rect area = GUILayoutUtility.GetRect(300, 10000, 300, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawPreview(area);
            EditorGUILayout.BeginVertical(GUILayout.Width(290));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < config.mounts.Length; i++)
            {
                var m = config.mounts[i];
                if (GUILayout.Toggle(selected == i, m.id + " | " + m.group + " | " + m.weapon, "Button")) selected = i;
            }
            if (selected >= 0) DrawFields(config.mounts[selected]);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Drag green pivot / yellow muzzle. Scroll to zoom; middle drag to pan. Bow is up.", EditorStyles.miniLabel);
        }
        private bool ConfirmSwitch() => !dirty || EditorUtility.DisplayDialog("Unsaved armament", "Discard unsaved changes?", "Discard", "Cancel");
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
            EditorGUILayout.LabelField("Manual arc", m.manualArc.ToString("0.#") + "°");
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
            Handles.BeginGUI();
            for (int i=0;i<config.mounts.Length;i++)
            {
                var m=config.mounts[i]; Vector2 p=Point(m.usePivot?m.pivot:m.flares[0]);
                Handles.color = i==selected ? new Color(.3f,.9f,.7f) : new Color(.3f,.6f,.8f,.55f);
                float radius=Mathf.Min(area.width,area.height)*.22f;
                Vector3[] points=new Vector3[35]; points[0]=p; points[34]=p;
                for(int j=0;j<=32;j++){float a=(m.bearing-m.arc/2+m.arc*j/32)*Mathf.Deg2Rad;points[j+1]=p+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*radius;}
                Handles.DrawAAPolyLine(2,points);
                Handles.color = new Color(1f,.72f,.25f,.85f);
                for(int j=0;j<=32;j++){float a=(m.bearing-m.manualArc/2+m.manualArc*j/32)*Mathf.Deg2Rad;points[j+1]=p+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*radius;}
                Handles.DrawAAPolyLine(1,points);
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
        private void Save()
        {
            config.orientationVersion = 1;
            string dir="Assets/Resources/ShipArmaments";
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,config.shipId+".json"),JsonUtility.ToJson(config,true));
            AssetDatabase.Refresh(); dirty=false;
        }
    }
}
