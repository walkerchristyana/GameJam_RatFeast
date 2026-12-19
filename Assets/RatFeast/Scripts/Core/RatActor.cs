/*
ALGORITHM: RatActor (marks a character or ingredient that was placed in the scene by the builder)

1. kind says what it is: "npc" (a family member), "watcher" (cat, cardboard cat or human) or "item" (an ingredient).
2. id is the name the level design uses for it (for example "grandpa", "cat" or "thyme").
3. When a level starts, RatGame looks for a RatActor with the right kind and id and uses that object,
   so anything you move or change in the scene is what the player sees. If none is found, it makes one from the prefab.
*/
using UnityEngine;

public class RatActor : MonoBehaviour
{
    public string kind = "npc";
    public string id = "";
}
