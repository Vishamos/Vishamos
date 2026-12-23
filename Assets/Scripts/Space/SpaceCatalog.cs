using System;
using UnityEngine;

// 공간과 배치 오브젝트의 목록(명세 09 s5a). 순서가 컨트롤러 목록 순서다.
[CreateAssetMenu(fileName = "SpaceCatalog", menuName = "Vishamos/Space Catalog")]
public class SpaceCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("컨트롤러 목록에 나오는 이름이자 저장 키. 바꾸면 이전 저장값을 못 씀. 비우면 프리팹 이름으로 채워짐(프리팹이 없으면 직접 적기)")]
        [Delayed]
        [SerializeField] private string id;
        [SerializeField] private GameObject prefab;

        public string Id => id;
        public GameObject Prefab => prefab;

        public void FillId() => id = prefab.name;
    }

    [Tooltip("공간. 프리팹 루트에 SpaceRoot를 붙인다. 프리팹을 비우면 투명 공간")]
    [SerializeField] private Entry[] spaces = new Entry[0];
    [Tooltip("공간에 배치할 수 있는 오브젝트. 모든 공간이 함께 쓴다. 그림을 받으려면 프리팹에 SpaceObjectImage를 붙인다")]
    [SerializeField] private Entry[] objects = new Entry[0];

    public Entry[] Spaces => spaces;
    public Entry[] Objects => objects;

    private void OnValidate()
    {
        FillIds(spaces);
        FillIds(objects);
    }

    private static void FillIds(Entry[] entries)
    {
        for (int i = 0; i < entries.Length; i++)
            if (entries[i].Prefab && (string.IsNullOrEmpty(entries[i].Id) || IsCopiedId(entries, i)))
                entries[i].FillId();
    }

    // 인스펙터에서 항목을 추가하면 앞 항목이 복사된다. 프리팹까지 같으면 아직 고르기 전이라 두고, 프리팹을 바꾸면 채운다
    private static bool IsCopiedId(Entry[] entries, int index)
    {
        for (int k = 0; k < index; k++)
            if (entries[k].Id == entries[index].Id)
                return entries[k].Prefab != entries[index].Prefab;
        return false;
    }
}
