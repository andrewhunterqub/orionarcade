using UnityEngine;
using static Orion.LetsOpenA.View.ModelKit;

namespace Orion.LetsOpenA.View
{
    /// A simple figure (series task E12c): body, head, hair, eyes, an apron for staff, and a cup or a laptop.
    /// Faces local -z. Place() eases it towards where the sim says it is.
    public sealed class Person
    {
        public GameObject Root;
        Transform _cup, _laptop, _apron;
        Renderer _shirt, _head, _hair;
        Vector3 _pos; bool _placed; float _bob;

        public static Person Create(Transform parent)
        {
            var p = new Person { Root = new GameObject("Person") };
            var t = p.Root.transform; t.SetParent(parent);
            p._shirt = Part(t, PrimitiveType.Capsule, new Vector3(0, 0.55f, 0), new Vector3(0.42f, 0.5f, 0.32f), Mat(0x888888)).GetComponent<Renderer>();
            p._head = Part(t, PrimitiveType.Sphere, new Vector3(0, 1.22f, 0), new Vector3(0.34f, 0.36f, 0.34f), Mat(0xf1c27d)).GetComponent<Renderer>();
            p._hair = Part(t, PrimitiveType.Sphere, new Vector3(0, 1.32f, 0.03f), new Vector3(0.36f, 0.24f, 0.36f), Mat(0x2b1b10)).GetComponent<Renderer>();
            var head = p._head.transform;
            Part(head, PrimitiveType.Sphere, new Vector3(-0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), Mat(0x111111));
            Part(head, PrimitiveType.Sphere, new Vector3(0.18f, 0.05f, -0.42f), new Vector3(0.12f, 0.14f, 0.1f), Mat(0x111111));
            p._apron = Part(t, PrimitiveType.Cube, new Vector3(0, 0.5f, -0.15f), new Vector3(0.36f, 0.5f, 0.05f), Mat(0x2b2b2b)).transform;
            p._cup = Part(t, PrimitiveType.Cylinder, new Vector3(0.24f, 0.78f, -0.12f), new Vector3(0.09f, 0.07f, 0.09f), Mat(0xf2f2f2)).transform;
            Part(p._cup, PrimitiveType.Cylinder, new Vector3(0, 1.02f, 0), new Vector3(1.02f, 0.15f, 1.02f), Mat(0x6b3a1e));
            p._laptop = new GameObject("Laptop").transform; p._laptop.SetParent(t, false);
            Part(p._laptop, PrimitiveType.Cube, new Vector3(0, 0.76f, -0.42f), new Vector3(0.36f, 0.02f, 0.25f), Mat(0x9a9a9a));
            Part(p._laptop, PrimitiveType.Cube, new Vector3(0, 0.88f, -0.31f), new Vector3(0.36f, 0.24f, 0.02f), Mat(0x9a9a9a), new Vector3(-15, 0, 0));
            p._apron.gameObject.SetActive(false); p._cup.gameObject.SetActive(false); p._laptop.gameObject.SetActive(false);
            return p;
        }

        public void Dress(uint shirt, uint skin, uint hair, bool tall, bool apron = false)
        {
            _shirt.sharedMaterial = Mat(shirt); _head.sharedMaterial = Mat(skin); _hair.sharedMaterial = Mat(hair);
            Root.transform.localScale = Vector3.one * (tall ? 1f : 0.93f);
            _apron.gameObject.SetActive(apron);
        }

        bool _hasLaptop;
        public void Laptop(bool on) => _hasLaptop = on;

        public void Place(Vector3 pos, Vector3 face, bool seated, bool holding)
        {
            var t = Root.transform;
            if (!_placed) { _pos = pos; _placed = true; }
            var move = pos - _pos;
            _pos = Vector3.Lerp(_pos, pos, 1f - Mathf.Exp(-Time.deltaTime * 12f));
            if (move.sqrMagnitude > 0.0004f) { _bob += Time.deltaTime * 12f; if (!seated) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(new Vector3(-move.x, 0, -move.z)), Time.deltaTime * 10f); }
            if (seated && face.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(new Vector3(-face.x, 0, -face.z));
            float y = seated ? -0.12f : Mathf.Abs(Mathf.Sin(_bob)) * 0.04f;
            t.position = _pos + Vector3.up * y;
            _cup.gameObject.SetActive(holding && !(seated && _hasLaptop));
            _laptop.gameObject.SetActive(seated && _hasLaptop);
        }
    }

    public static class PeopleKit
    {
        public static uint Tint(uint c, uint hash) => ModelKit.Shade(c, 0.8f + (hash % 40) / 100f);
        public static uint SkinOf(uint h) => new uint[] { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0xffdbac, 0xd9a066 }[h % 6];
        public static uint HairOf(uint h) => new uint[] { 0x2b1d14, 0x6b4226, 0xd9b26b, 0x1a1a1a, 0xa0522d, 0x9a9a9a }[h % 6];
    }
}
