using Paws.Shared;
using UnityEngine;

namespace Paws.Games.Lastbell
{
    /// <summary>木架外面一圈奶白的瓷边，上面一圈箭头：颜色是现在要接的颜色，箭头指着往哪边轮，还慢慢往那边转。不用读字也看得懂。</summary>
    sealed class BellRing
    {
        const int Arrows=18;
        const float Radius=.291f, Wide=.0165f, Long=.046f, Thick=.024f;
        static readonly Mesh[] shapes=new Mesh[2];
        readonly Transform ring;
        readonly MeshFilter shape;
        readonly Material dye;
        int way;

        public BellRing(Transform parent)
        {
            Paws.World.Shapes.Put("Enamel",parent,Paws.World.Shapes.Turned("BellEnamel",96,false,false,
                new Vector3(Radius+.0235f,0),new Vector3(Radius+.0235f,.0028f),new Vector3(Radius-.0235f,.0028f),new Vector3(Radius-.0235f,0)),
                PawsMat.Lit("#F2E4C6",.2f),shadow:false);
            Paws.World.Shapes.Put("EnamelEdge",parent,Paws.World.Shapes.Turned("BellEnamelEdge",96,false,false,
                new Vector3(Radius+.0265f,0),new Vector3(Radius+.0265f,.0024f),new Vector3(Radius-.0265f,.0024f),new Vector3(Radius-.0265f,0)),
                PawsMat.Lit("#C0953F",.5f),shadow:false);
            ring=Prim.Node("Order",parent,Vector3.up*.0034f);
            shape=ring.gameObject.AddComponent<MeshFilter>();
            var r=ring.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial=dye=new Material(PawsMat.Lit("#FFFFFF",.05f)) { name="BellRing", hideFlags=HideFlags.DontSave };
        }

        public void Set(Color colour,int direction)
        {
            dye.SetColor("_BaseColor",colour);
            if (way==direction) return;
            way=direction;
            shape.sharedMesh=Shape(way>0);
        }

        public void Step(float dt)
        {
            if (!Paws.Core.GameSettings.Current.ReduceShake) ring.localRotation*=Quaternion.Euler(0,way*dt*9,0);
        }

        // 每个箭头是一个“>”，沿着圆圈排。从上往下看，角度变大就是顺时针。
        static Mesh Shape(bool clockwise)
        {
            int id=clockwise?0:1;
            if (shapes[id]!=null) return shapes[id];
            var v=new Vector3[Arrows*6];
            var tri=new int[Arrows*12];
            float s=clockwise?1:-1;
            for (int i=0;i<Arrows;i++)
            {
                float mid=i*Mathf.PI*2/Arrows;
                Vector3 On(float ahead,float outward)
                {
                    float a=mid+s*ahead/Radius, r=Radius+outward;
                    return new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r);
                }
                int k=i*6;
                v[k]=On(-Long/2,Wide); v[k+1]=On(Long/2-Thick,0); v[k+2]=On(-Long/2,-Wide);
                v[k+3]=On(-Long/2+Thick,Wide); v[k+4]=On(Long/2,0); v[k+5]=On(-Long/2+Thick,-Wide);
                int[] q={k,k+3,k+4,k,k+4,k+1,k+1,k+4,k+5,k+1,k+5,k+2};
                for (int j=0;j<12;j+=3)
                {
                    tri[i*12+j]=q[j];
                    tri[i*12+j+1]=q[j+(clockwise?1:2)];
                    tri[i*12+j+2]=q[j+(clockwise?2:1)];
                }
            }
            var m=new Mesh { name="BellRing"+id, hideFlags=HideFlags.DontSave, vertices=v, triangles=tri };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return shapes[id]=m;
        }
    }
}
