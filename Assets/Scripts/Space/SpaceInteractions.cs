using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 오브젝트(씬 인스턴스나 프리팹 에셋)에 붙은 ISpaceInteraction을 찾는다(명세 09 i6a·i7).
public static class SpaceInteractions
{
    // 꺼진 자식도 찾는다. Id가 비었거나 앞과 겹친 것은 빼고 skipped로 알린다
    public static List<ISpaceInteraction> Collect(GameObject root, out bool skipped)
    {
        skipped = false;
        var result = new List<ISpaceInteraction>();
        if (!root)
            return result;
        foreach (ISpaceInteraction interaction in root.GetComponentsInChildren<ISpaceInteraction>(true))
        {
            if (string.IsNullOrEmpty(interaction.Id) || result.Exists(i => i.Id == interaction.Id))
                skipped = true;
            else
                result.Add(interaction);
        }
        return result;
    }

    public static ISpaceInteraction Find(GameObject root, string id)
    {
        return Collect(root, out _).Find(i => i.Id == id);
    }

    public static JArray ToJson(GameObject root)
    {
        var list = new JArray();
        foreach (ISpaceInteraction interaction in Collect(root, out _))
            list.Add(new JObject { ["id"] = interaction.Id, ["type"] = interaction.Type.ToString() });
        return list;
    }
}
