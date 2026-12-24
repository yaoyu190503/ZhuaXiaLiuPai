using NUnit.Framework;
using Paws.Core;
using Paws.Shared;

namespace Paws.Tests.Core
{
    public class CardArtTests
    {
        [Test] public void EveryFaceAndBack_HasArt()
        {
            Assert.IsNotNull(CardArt.Back(), "牌背");
            foreach (var f in CardCatalog.AllFaces()) { var t = CardArt.Front(f); Assert.IsNotNull(t, f.DisplayName); Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(t.format), f.DisplayName + " 没压缩：" + t.format); }
        }
    }
}
