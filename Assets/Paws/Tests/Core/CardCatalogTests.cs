using System.Linq;
using NUnit.Framework;
using Paws.Core;
using Paws.Shared;

namespace Paws.Tests.Core
{
    public class CardCatalogTests
    {
        [Test] public void FortyFaces_AllDifferent() { var f = CardCatalog.AllFaces(); Assert.AreEqual(40, f.Count); Assert.AreEqual(40, f.Select(x => x.ArtName).Distinct().Count()); }
        [Test] public void Deck_Is80_WithPlannedCounts()
        {
            var d = CardCatalog.BuildDeck(); int N(CardKind k) => d.Count(c => c.Face.Kind == k);
            Assert.AreEqual(CardCatalog.DeckSize, d.Count); Assert.AreEqual(80, d.Select(c => c.Id).Distinct().Count());
            Assert.AreEqual(new[] { 50, 10, 10, 6, 4 }, new[] { N(CardKind.Normal), N(CardKind.Ledger), N(CardKind.Bell), N(CardKind.Extra), N(CardKind.Draw) });
        }
        [Test] public void Seats_FaceTableCentre([Values(4, 5, 6)] int n)
        {
            for (int i = 0; i < n; i++) { var p = SeatMetrics.Seat(i, n); Assert.Less((p.position + p.rotation * UnityEngine.Vector3.forward * SeatMetrics.SeatDistance).magnitude, 1e-4f); }
        }
        [Test] public void HandTargets_AreWithinReach()
        {
            float max = SeatMetrics.UpperArm + SeatMetrics.ForeArm;
            foreach (var v in new[] { SeatMetrics.FanHand, SeatMetrics.Mouth, SeatMetrics.Chin, SeatMetrics.Nape, SeatMetrics.TableEdge, SeatMetrics.LowHand, SeatMetrics.Ashtray, SeatMetrics.PalmRest })
                Assert.Less((v - SeatMetrics.Shoulder).magnitude, max, v.ToString());
        }
    }
}
