#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Mejora visual NO destructiva de la escena existente: no cambia puertas,
/// GameManager, colliders de pistas, controles ni estados de victoria.
/// Ejecutable en batchmode con -executeMethod AgentPVisualUpgrade.Apply.
/// </summary>
public static class AgentPVisualUpgrade
{
    const string Root = "Assets/AgenteP";
    const string ScenePath = Root + "/Scenes/AgenteP_Episodio1.unity";
    const string ArtPath = Root + "/Textures/ClueIcons/";
    const string MaterialPath = Root + "/Materials/";

    static Material MakeMat(string name, Color color, float metallic, float smoothness, bool emission = false)
    {
        string path = MaterialPath + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (!s) s = Shader.Find("Standard");
        m = new Material(s);
        m.name = name;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        else m.color = color;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission) {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 1.25f);
        }
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, Vector3 rotation)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.position = pos;
        o.transform.rotation = Quaternion.Euler(rotation);
        o.transform.localScale = size;
        o.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Collider col = o.GetComponent<Collider>();
        if (col) UnityEngine.Object.DestroyImmediate(col); // decoracion sin bloquear al detective
        return o;
    }

    static void TextureMaterial(string name, string texName, float repeat, float normalStrength)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath + name + ".mat");
        if (!m) return;
        string texPath = Root + "/Textures/" + texName + "_BaseColor.png";
        string normPath = Root + "/Textures/" + texName + "_Normal.png";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        var importer = AssetImporter.GetAtPath(normPath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.NormalMap) {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
        if (texture && m.HasProperty("_BaseMap")) {
            m.SetTexture("_BaseMap",texture);
            m.SetTextureScale("_BaseMap",Vector2.one * repeat);
            m.SetColor("_BaseColor",Color.white);
        }
        if (normal && m.HasProperty("_BumpMap")) {
            m.SetTexture("_BumpMap",normal);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale",normalStrength);
        }
        EditorUtility.SetDirty(m);
    }

    static Material IconMaterial(string id)
    {
        string matPath = MaterialPath + "S15_Icono_" + id + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m) return m;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (!s) s = Shader.Find("Unlit/Transparent");
        m = new Material(s); m.name = "Icono_" + id;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + id + ".png");
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap",tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex",tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",Color.white);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface",1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend",0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend",5f);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend",10f);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite",0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m,matPath);
        return m;
    }

    static void ReplaceClueMarkers()
    {
        var clues = UnityEngine.Object.FindObjectsByType<AgentPInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int count = 0;
        foreach (var clue in clues)
        {
            if (clue.kind != AgentPInteractable.Kind.Evidence) continue;
            if (clue.glowObject) {
                var old = clue.glowObject;
                clue.glowObject = null;
                if (old) UnityEngine.Object.DestroyImmediate(old);
            }
            // El original es un orbe azul: se sustituye por un icono tematico.
            foreach (Transform child in clue.transform) {
                if (child.name.StartsWith("S15_Icono_")) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            string id = clue.evidenceId;
            if (string.IsNullOrEmpty(id)) continue;
            var prefab = new GameObject("S15_Icono_" + id);
            prefab.transform.SetParent(clue.transform,false);
            prefab.transform.localPosition = new Vector3(0f,0.88f,0f);
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Icono_" + id;
            face.transform.SetParent(prefab.transform,false);
            face.transform.localPosition = Vector3.zero;
            face.transform.localScale = new Vector3(0.56f,0.56f,1f);
            var collider = face.GetComponent<Collider>();
            if (collider) UnityEngine.Object.DestroyImmediate(collider);
            face.GetComponent<MeshRenderer>().sharedMaterial = IconMaterial(id);
            prefab.AddComponent<AgentPEvidenceBillboard>();
            // El componente original oculta el indicador cuando se recoge la pista.
            clue.glowObject = prefab;
            var lights = clue.GetComponentsInChildren<Light>(true);
            foreach (var l in lights) {
                l.intensity = Mathf.Min(l.intensity,0.50f);
                l.range = Mathf.Min(l.range,2.5f);
            }
            EditorUtility.SetDirty(clue);
            count++;
        }
        Debug.Log("AGENTE P S15: iconos de pista colocados: " + count + "/10");
        if (count != 10) Debug.LogWarning("Se esperaban 10 pistas; se encontraron " + count + ". Revisa la escena.");
    }

    static void ImproveLightingAndProps()
    {
        var existing = GameObject.Find("AgenteP_S15_Decoracion");
        if (existing) UnityEngine.Object.DestroyImmediate(existing);
        var root = new GameObject("AgenteP_S15_Decoracion").transform;
        Material iron = MakeMat("S15_Metal_industrial",new Color(.20f,.26f,.29f),.45f,.3f);
        Material dark = MakeMat("S15_Techo_grafito",new Color(.08f,.10f,.13f),.03f,.18f);
        Material amber = MakeMat("S15_Senal_ambar",new Color(.72f,.51f,.14f),.13f,.27f,true);
        Material wood = MakeMat("S15_Madera_cajas",new Color(.29f,.19f,.12f),0,.25f);
        Material glass = MakeMat("S15_Cristal_luz",new Color(.38f,.58f,.63f),.25f,.62f,true);
        // Techo de oficina y almacen: evita el enorme cielo claro del escenario anterior.
        Cube("Techo_Oficina",root,new Vector3(0,4.15f,5f),new Vector3(18.2f,.18f,30f),dark,Vector3.zero);
        Cube("Techo_Almacen",root,new Vector3(0,7.12f,75f),new Vector3(21.1f,.20f,36f),dark,Vector3.zero);
        // Canales y luminarias en techo. Sin sombras dinamicas ni colliders extra.
        for (int i=0;i<5;i++) {
            float z=-6f+i*5.3f;
            Cube("Viga_oficina_"+i,root,new Vector3(0,3.95f,z),new Vector3(17.6f,.19f,.24f),iron,Vector3.zero);
        }
        for (int i=0;i<6;i++) {
            float z=60f+i*6.0f;
            Cube("Viga_almacen_"+i,root,new Vector3(0,6.85f,z),new Vector3(20.6f,.26f,.24f),iron,Vector3.zero);
        }
        for (int i=0;i<5;i++) {
            float z=-5f+i*5.9f;
            Cube("Lampara_techo_"+i,root,new Vector3(0,3.78f,z),new Vector3(1.55f,.06f,.34f),glass,Vector3.zero);
        }
        // Zocalos industriales, tuberias y elementos visuales contra las paredes.
        foreach (float z in new[]{-3f,5f,13f,25f,36f,47f,65f,76f,87f}) {
            float x = z < 20f ? 8.62f : (z<57f ? 6.6f : 10.0f);
            float y = z < 57f ? 2.35f : 4.25f;
            Cube("Tuberia_pared_"+z,root,new Vector3(x-.10f,y,z),new Vector3(.13f,.13f,3.6f),iron,Vector3.zero);
            Cube("Abrazadera_pared_"+z,root,new Vector3(x-.20f,y,z),new Vector3(.27f,.35f,.14f),amber,Vector3.zero);
        }
        // Objetos ambientales discretos contra los lados, sin invadir el recorrido.
        for(int i=0;i<4;i++) {
            float z=65f+i*7f;
            float x= i%2==0 ? -8.6f : 8.5f;
            Cube("Tarima_almacen_"+i,root,new Vector3(x,.12f,z),new Vector3(2.2f,.24f,1.55f),wood,Vector3.zero);
            Cube("Caja_almacen_"+i,root,new Vector3(x,.65f,z),new Vector3(1.45f,.86f,1.05f),wood,new Vector3(0,11f*i,0));
        }
        foreach (float z in new[]{28f,37f,46f}) {
            Cube("Tapa_registro_callejon_"+z,root,new Vector3(4.2f,.016f,z),new Vector3(.9f,.025f,.72f),iron,Vector3.zero);
            Cube("Borde_registro_callejon_"+z,root,new Vector3(4.2f,.035f,z),new Vector3(.95f,.018f,.07f),amber,Vector3.zero);
        }
        Camera cam=Camera.main;
        if(cam){cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.035f,.054f,.075f);EditorUtility.SetDirty(cam);}
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.21f,.23f,.28f);
        RenderSettings.fog=true;
        RenderSettings.fogColor=new Color(.045f,.065f,.078f);
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogDensity=.015f;
        // Se mantiene el postprocesamiento URP existente y el gameplay sin cambios.
    }

    [MenuItem("Tools/Agente P/5 - Aplicar graficos e iconos de 10 pistas")]
    public static void Apply()
    {
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) {
            Debug.LogError("No existe la escena " + ScenePath);
            return;
        }
        if (!AssetDatabase.IsValidFolder(MaterialPath.TrimEnd('/')))
            AssetDatabase.CreateFolder(Root,"Materials");
        // Respaldo externo al directorio Assets, antes de tocar la escena.
        string fullScene = Path.Combine(Directory.GetCurrentDirectory(),ScenePath);
        string backupDir = Path.Combine(Directory.GetCurrentDirectory(),"AgenteP_Respaldo_VisualS15");
        Directory.CreateDirectory(backupDir);
        string backup = Path.Combine(backupDir,"AgenteP_Episodio1_ANTES_S15.unity");
        if (!File.Exists(backup)) File.Copy(fullScene,backup);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        TextureMaterial("Piso_humedo","Piso_humedo",2.0f,.48f);
        TextureMaterial("Piso_humedo_alt","Piso_humedo_alt",2.0f,.48f);
        TextureMaterial("Pared_sucia","Pared_sucia",2.0f,.43f);
        TextureMaterial("Pared_oscura","Pared_oscura",2.0f,.40f);
        TextureMaterial("Madera_vieja","Madera_vieja",1.5f,.38f);
        TextureMaterial("Metal_oxidado","Metal_oxidado",1.5f,.47f);
        TextureMaterial("Concreto","Concreto",2.0f,.40f);
        ReplaceClueMarkers();
        ImproveLightingAndProps();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("AGENTE P S15 VISUAL OK: se guardo la escena mejorada; revisa los 10 iconos y prueba interacciones.");
    }
}
#endif
