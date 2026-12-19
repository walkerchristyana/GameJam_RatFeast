/*
ALGORITHM: RatUI (the list of every screen and on-screen element, so the game can find them)

1. The builder makes the whole interface out of normal Unity UI objects (Images, Texts, Buttons, Sliders, Toggles)
   using the Cozy UI Pack pictures, and saves it as the prefab PF_RatFeastUI.
2. While building, it writes each object's path (for example "HUD/Task/Text") and the object itself into two lists.
3. Go(path) gives back the object for a path, and Get<T>(path) gives back a component on it (a Text, an Image...).
4. Because the lists hold the objects themselves, you can rename, move, recolour or resize anything in the
   Hierarchy and the game still finds it.
*/
using System.Collections.Generic;
using UnityEngine;

public class RatUI : MonoBehaviour
{
    public List<string> paths = new List<string>();
    public List<GameObject> objects = new List<GameObject>();

    Dictionary<string, GameObject> lookup;

    public GameObject Go(string path)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, GameObject>();
            for (int i = 0; i < paths.Count && i < objects.Count; i++)
            {
                lookup[paths[i]] = objects[i];
            }
        }
        GameObject g;
        if (lookup.TryGetValue(path, out g) && g != null)
        {
            return g;
        }
        Debug.LogWarning("Rat Feast UI: missing " + path + ". Run Rat Feast > Rebuild UI.");
        return null;
    }

    public T Get<T>(string path) where T : Component
    {
        GameObject g = Go(path);
        return g != null ? g.GetComponent<T>() : null;
    }
}
