using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ItWillFit.Tests
{
    public sealed class CargoValueTests
    {
        [TestCase(1200, 65, 100, 780)]
        [TestCase(50, 30, 60, 25)]
        [TestCase(50, 3, 60, 3)]
        [TestCase(50, -1, 60, 0)]
        [TestCase(50, 999, 60, 50)]
        [TestCase(0, 1, 1, 0)]
        public void ValueIsRoundedAndClamped(int price, int hp, int maxHp, int expected) =>
            Assert.That(CargoValue.AtHp(price, hp, maxHp), Is.EqualTo(expected));

        [Test]
        public void AllTwelveAuthoredDefinitionsMatchTheGddAndTheirPrefab()
        {
            (string name, int value, int hp)[] expected =
            {
                ("SmallBox",50,60), ("LargeBox",100,80), ("Refrigerator",1200,100), ("Sofa",800,120),
                ("Desk",350,80), ("Chair",150,60), ("Bed",900,120), ("Drum",80,150),
                ("Ladder",120,100), ("CoatRack",60,40), ("Tire",150,200), ("Dumbbell",80,250)
            };
            var ids = new HashSet<string>();
            foreach (var item in expected)
            {
                CargoDefinition asset = AssetDatabase.LoadAssetAtPath<CargoDefinition>(
                    $"Assets/_Game/Data/CargoDefinitions/{item.name}.asset");
                Assert.That(asset, Is.Not.Null, item.name);
                Assert.That(asset.DataId, Is.Not.Empty);
                Assert.That(ids.Add(asset.DataId), Is.True);
                Assert.That(asset.DisplayName, Is.Not.Empty);
                Assert.That(asset.InitialValue, Is.EqualTo(item.value));
                Assert.That(asset.MaxHp, Is.EqualTo(item.hp));
                Assert.That(asset.MinimumImpulse, Is.GreaterThan(0f));
                Assert.That(asset.Prefab.GetComponent<CargoHealth>().Definition, Is.SameAs(asset));
                Assert.That(asset.Prefab.GetComponent<CargoDamageHandler>(), Is.Not.Null);
                Assert.That(asset.Prefab.GetComponentsInChildren<Rigidbody>().Length, Is.EqualTo(1));
            }
        }
    }
}
