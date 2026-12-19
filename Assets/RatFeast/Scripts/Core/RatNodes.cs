/*
ALGORITHM: RatNodes (the parts list of a model or level, saved on its prefab or scene object)

1. The builder puts this on the top object of every model prefab and on the "Level data" object in each level scene.
2. bundleName is the name of the exported file the object came from (for example Rodent_grandpa).
3. nodes is the list of every part in the same order as the export, so the game can find a part by its number
   (the "body" of a rat is node 1, the "head" node 4, and so on).
4. extraJson is the extra information that came with the export: which parts are the body, head, tail, legs,
   and for a level the whole level design (tasks, collision boxes, floor zones, hiding spots...).
5. hemiSky, hemiGround and hemiIntensity are the soft sky light of a level.
*/
using System.Collections.Generic;
using UnityEngine;

public class RatNodes : MonoBehaviour
{
    public string bundleName = "";
    public List<Transform> nodes = new List<Transform>();
    [TextArea(2, 6)]
    public string extraJson = "{}";
    public Color hemiSky = Color.white;
    public Color hemiGround = new Color(0.4f, 0.35f, 0.3f);
    public float hemiIntensity = 1f;
}
