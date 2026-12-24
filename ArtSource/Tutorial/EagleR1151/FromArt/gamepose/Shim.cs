// As much of UnityEngine as the eagle's pose code needs, so that it runs without Unity (run.sh).
using System; using System.Collections.Generic;
namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z; public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 forward => new Vector3(0,0,1); public static Vector3 up => new Vector3(0,1,0); public static Vector3 right => new Vector3(1,0,0);
        public static Vector3 left => new Vector3(-1,0,0); public static Vector3 zero => new Vector3(0,0,0); public static Vector3 one => new Vector3(1,1,1); public static Vector3 down => new Vector3(0,-1,0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x,-a.y,-a.z); public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x*k,a.y*k,a.z*k);
        public static Vector3 operator *(float k, Vector3 a) => a*k; public static Vector3 operator /(Vector3 a, float k) => a*(1f/k);
        public static float Dot(Vector3 a, Vector3 b) => a.x*b.x+a.y*b.y+a.z*b.z; public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y*b.z-a.z*b.y, a.z*b.x-a.x*b.z, a.x*b.y-a.y*b.x);
        public float sqrMagnitude => Dot(this,this); public float magnitude => (float)Math.Sqrt(sqrMagnitude); public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this/m : zero; } }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a+(b-a)*t; public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => LerpUnclamped(a,b,Mathf.Clamp01(t));
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t)   // (two directions of length 1)
        {
            t = Mathf.Clamp01(t); float w = (float)Math.Acos(Mathf.Clamp(Dot(a, b), -1f, 1f)), s = (float)Math.Sin(w);
            return s < 1e-4f ? Lerp(a, b, t).normalized : (float)(Math.Sin((1 - t) * w) / s) * a + (float)(Math.Sin(t * w) / s) * b;
        }
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static float Distance(Vector3 a, Vector3 b) => (a-b).magnitude;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - n*(Dot(v,n)/Dot(n,n));
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) { double d = Dot(a.normalized,b.normalized); return (float)(Math.Acos(d<-1?-1:d>1?1:d)*180/Math.PI)*(Dot(axis,Cross(a,b))>=0?1:-1); }
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { var v=b-a; float m=v.magnitude; return m<=d||m<1e-9f?b:a+v*(d/m); }
    }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } public float magnitude => (float)Math.Sqrt(x*x+y*y); }
    public struct Quaternion
    {
        public float x,y,z,w; public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
        public static Quaternion identity => new Quaternion(0,0,0,1);
        public static Quaternion AngleAxis(float deg, Vector3 n) { n = n.normalized; double h = deg*Math.PI/360; float s=(float)Math.Sin(h); return new Quaternion(n.x*s,n.y*s,n.z*s,(float)Math.Cos(h)); }
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y, a.w*b.y+a.y*b.w+a.z*b.x-a.x*b.z, a.w*b.z+a.z*b.w+a.x*b.y-a.y*b.x, a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x,q.y,q.z); var t = Vector3.Cross(u,v)*2f; return v + t*q.w + Vector3.Cross(u,t); }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x,-q.y,-q.z,q.w);
        public static Quaternion Euler(float x,float y,float z) => AngleAxis(y,Vector3.up)*AngleAxis(x,Vector3.right)*AngleAxis(z,Vector3.forward);
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) { t=Mathf.Clamp01(t); float d=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w; if(d<0){d=-d;b=new Quaternion(-b.x,-b.y,-b.z,-b.w);} float p,q; if(d>.9995f){p=1-t;q=t;} else {double th=Math.Acos(d),s=Math.Sin(th);p=(float)(Math.Sin((1-t)*th)/s);q=(float)(Math.Sin(t*th)/s);} var r=new Quaternion(a.x*p+b.x*q,a.y*p+b.y*q,a.z*p+b.z*q,a.w*p+b.w*q); float m=(float)Math.Sqrt(r.x*r.x+r.y*r.y+r.z*r.z+r.w*r.w); return new Quaternion(r.x/m,r.y/m,r.z/m,r.w/m); }
        public static Quaternion LookRotation(Vector3 f, Vector3 u) { f=f.normalized; var r=Vector3.Cross(u,f).normalized; u=Vector3.Cross(f,r); float m00=r.x,m01=u.x,m02=f.x,m10=r.y,m11=u.y,m12=f.y,m20=r.z,m21=u.z,m22=f.z, tr=m00+m11+m22; float S; if(tr>0){S=(float)Math.Sqrt(tr+1)*2;return new Quaternion((m21-m12)/S,(m02-m20)/S,(m10-m01)/S,.25f*S);} if(m00>m11&&m00>m22){S=(float)Math.Sqrt(1+m00-m11-m22)*2;return new Quaternion(.25f*S,(m01+m10)/S,(m02+m20)/S,(m21-m12)/S);} if(m11>m22){S=(float)Math.Sqrt(1+m11-m00-m22)*2;return new Quaternion((m01+m10)/S,.25f*S,(m12+m21)/S,(m02-m20)/S);} S=(float)Math.Sqrt(1+m22-m00-m11)*2;return new Quaternion((m02+m20)/S,(m12+m21)/S,.25f*S,(m10-m01)/S); }
    }
    public static class Mathf
    {
        public const float PI=(float)Math.PI, Deg2Rad=PI/180f, Rad2Deg=180f/PI;
        public static float Clamp01(float v)=>v<0?0:v>1?1:v; public static float Clamp(float v,float a,float b)=>v<a?a:v>b?b:v; public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
        public static float SmoothStep(float a,float b,float t){t=Clamp01(t);t=-2f*t*t*t+3f*t*t;return b*t+a*(1f-t);} public static float InverseLerp(float a,float b,float v)=>a!=b?Clamp01((v-a)/(b-a)):0f;
        public static float Sin(float v)=>(float)Math.Sin(v); public static float Cos(float v)=>(float)Math.Cos(v); public static float Asin(float v)=>(float)Math.Asin(v); public static float Acos(float v)=>(float)Math.Acos(v); public static float MoveTowards(float a,float b,float d)=>Math.Abs(b-a)<=d?b:a+Math.Sign(b-a)*d; public static float Atan2(float a,float b)=>(float)Math.Atan2(a,b);
        public static float Exp(float v)=>(float)Math.Exp(v); public static float Sqrt(float v)=>(float)Math.Sqrt(v); public static float Abs(float v)=>Math.Abs(v); public static float Sign(float v)=>v>=0?1:-1; public static float Max(float a,float b)=>a>b?a:b; public static float Min(float a,float b)=>a<b?a:b;
        public static float DeltaAngle(float a,float b){float d=Repeat(b-a,360f);return d>180f?d-360f:d;}
        public static float SmoothDampAngle(float a,float b,ref float v,float time,float most,float dt)
        { b=a+DeltaAngle(a,b); float o=2f/time,x=o*dt,e=1f/(1f+x+.48f*x*x+.235f*x*x*x),c=Clamp(a-b,-most*time,most*time),want=a-c,t=(v+o*c)*dt; v=(v-o*t)*e; float r=want+(c+t)*e; if((b-a>0f)==(r>b)){r=b;v=(r-b)/dt;} return r; }
        public static int Max(int a,int b)=>a>b?a:b; public static int Min(int a,int b)=>a<b?a:b; public static int Clamp(int v,int a,int b)=>v<a?a:v>b?b:v;
        public static float Repeat(float t,float l)=>Clamp(t-(float)Math.Floor(t/l)*l,0,l);
    }
    public class Component { public Transform transform; }
    public class Mesh { public Bounds bounds; public string[] shapes = {}; public int blendShapeCount => shapes.Length; public string GetBlendShapeName(int i) => shapes[i]; }
    public struct Bounds { public Vector3 center, extents; }
    public class SkinnedMeshRenderer : Component { public bool updateWhenOffscreen; public Mesh sharedMesh; public float[] weights = new float[8]; public void SetBlendShapeWeight(int i, float w) => weights[i] = w; }
    public class Transform : Component
    {
        public string name; public Transform parent; public Vector3 localPosition; public Quaternion localRotation = Quaternion.identity; public Vector3 localScale = Vector3.one; public List<Transform> kids = new List<Transform>(); public List<Component> parts = new List<Component>();
        public Transform(string n, Transform p) { name=n; parent=p; transform=this; if(p!=null) p.kids.Add(this); }
        public Quaternion rotation { get => parent==null?localRotation:parent.rotation*localRotation; set => localRotation = parent==null?value:Quaternion.Inverse(parent.rotation)*value; }
        public Vector3 TransformPoint(Vector3 v) { var s=Vector3.Scale(v,localScale); s=localPosition+localRotation*s; return parent==null?s:parent.TransformPoint(s); }
        public Vector3 InverseTransformPoint(Vector3 v) { if(parent!=null) v=parent.InverseTransformPoint(v); v=Quaternion.Inverse(localRotation)*(v-localPosition); return new Vector3(v.x/localScale.x,v.y/localScale.y,v.z/localScale.z); }
        public Vector3 position { get => parent==null?localPosition:parent.TransformPoint(localPosition); set => localPosition = parent==null?value:parent.InverseTransformPoint(value); }
        public Vector3 lossyScale => parent==null?localScale:Vector3.Scale(parent.lossyScale,localScale);
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position=p; rotation=q; }
        public T[] GetComponentsInChildren<T>(bool all) where T:class { var l=new List<T>(); Walk(l); return l.ToArray(); }
        void Walk<T>(List<T> l) where T:class { if(this is T t) l.Add(t); foreach(var c in parts) if(c is T p) l.Add(p); foreach(var k in kids) k.Walk(l); }
    }
    public static class Time { public static float time, deltaTime; }
    // (still: nothing comes by chance - the middle of a span about 0, and any wait for ever)
    public static class Random { static System.Random r=new System.Random(5); public static bool still; public static float Range(float a,float b)=>still?(a>0f?1e6f:(a+b)/2f):a+(b-a)*(float)r.NextDouble(); }
}
