/*
ALGORITHM: RatPaths (where each model's prefab lives, shared by the game and the builder)

1. Every exported model has a bundle name like Rodent_grandpa, Human_chef, Item_onion or TT_house_doormat.
2. Folder(name) picks its folder under Resources/RatFeast/Prefabs from the first word:
   Rodent -> Characters/Family, Human -> Characters/Humans, Watcher -> Characters/Watchers, Item -> Ingredients,
   Shaker -> Shakers, ShakerType -> Shakers/Empty, TT -> TinyTreats/<pack name>.
3. PrefabName(name) makes the file name: PF_ plus a word for the kind plus the name in capitals,
   for example PF_Rat_Grandpa, PF_Ingredient_Onion, PF_TT_House_Doormat.
4. Resource(name) joins them into the path Resources.Load needs (no "Assets/..." and no ".prefab").
5. Title(word) turns "pothos_plant_small" into "PothosPlantSmall" for file names.
*/
using System.Text;

public static class RatPaths
{
    public const string PrefabResources = "RatFeast/Prefabs";

    public static string Title(string word)
    {
        StringBuilder sb = new StringBuilder();
        bool up = true;
        foreach (char ch in word)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(up ? char.ToUpper(ch) : ch);
                up = false;
            }
            else
            {
                up = true;
            }
        }
        return sb.ToString();
    }

    public static string Folder(string bundle)
    {
        if (bundle.StartsWith("Rodent_")) return "Characters/Family";
        if (bundle.StartsWith("Human_")) return "Characters/Humans";
        if (bundle.StartsWith("Watcher_")) return "Characters/Watchers";
        if (bundle.StartsWith("Item_")) return "Ingredients";
        if (bundle.StartsWith("ShakerType_")) return "Shakers/Empty";
        if (bundle.StartsWith("Shaker_")) return "Shakers";
        if (bundle.StartsWith("TT_"))
        {
            string rest = bundle.Substring(3);
            int cut = rest.IndexOf('_');
            return "TinyTreats/" + Title(cut > 0 ? rest.Substring(0, cut) : rest);
        }
        return "Other";
    }

    public static string PrefabName(string bundle)
    {
        int cut = bundle.IndexOf('_');
        string rest = cut > 0 ? bundle.Substring(cut + 1) : bundle;
        if (bundle.StartsWith("Rodent_")) return "PF_Rat_" + Title(rest);
        if (bundle.StartsWith("Human_")) return "PF_Human_" + Title(rest);
        if (bundle.StartsWith("Watcher_")) return "PF_Watcher_" + Title(rest);
        if (bundle.StartsWith("Item_")) return "PF_Ingredient_" + Title(rest);
        if (bundle.StartsWith("ShakerType_")) return "PF_ShakerEmpty_" + Title(rest);
        if (bundle.StartsWith("Shaker_")) return "PF_Shaker_" + Title(rest);
        if (bundle.StartsWith("TT_"))
        {
            int c2 = rest.IndexOf('_');
            return "PF_TT_" + Title(c2 > 0 ? rest.Substring(c2 + 1) : rest);
        }
        return "PF_" + Title(bundle);
    }

    public static string Resource(string bundle)
    {
        return PrefabResources + "/" + Folder(bundle) + "/" + PrefabName(bundle);
    }
}
