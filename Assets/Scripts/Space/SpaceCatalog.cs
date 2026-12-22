using System;
using UnityEngine;

// 공간과 배치 오브젝트의 목록(명세 09 s5a). 순서가 컨트롤러 목록 순서다.
[CreateAssetMenu(fileName = "SpaceCatalog", menuName = "Vishamos/Space Catalog")]
public class SpaceCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("컨트롤러가 보내는 값과 똑같이 적는다(대소문자·공백 포함). 저장 키이기도 해서 바꾸면 이전 저장값을 못 씀")]
        [SerializeField] private string id;
        [SerializeField] private GameObject prefab;

        public string Id => id;
        public GameObject Prefab => prefab;
    }

    [Tooltip("공간. 프리팹 루트에 SpaceRoot를 붙인다. 프리팹을 비우면 투명 공간")]
    [SerializeField] private Entry[] spaces = new Entry[0];
    [Tooltip("공간에 배치할 수 있는 오브젝트. 모든 공간이 함께 쓴다. 그림을 받으려면 프리팹에 SpaceObjectImage를 붙인다")]
    [SerializeField] private Entry[] objects = new Entry[0];

    public Entry[] Spaces => spaces;
    public Entry[] Objects => objects;
}
