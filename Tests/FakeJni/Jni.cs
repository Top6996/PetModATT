using System; using System.Collections.Generic; using System.Runtime.InteropServices;
// Same public shape as the headset wrapper: jvalue is blittable and arrays use an IL2CPP type built from T[].
public class Il2CppStructArray<T> where T : unmanaged { public readonly T[] Items; public Il2CppStructArray(T[] a){Items=a;} public Il2CppStructArray(long n){Items=new T[n];} }
namespace UnityEngine {
[StructLayout(LayoutKind.Explicit)] public struct jvalue { [FieldOffset(0)] public bool z; [FieldOffset(0)] public sbyte b; [FieldOffset(0)] public char c; [FieldOffset(0)] public short s; [FieldOffset(0)] public int i; [FieldOffset(0)] public long j; [FieldOffset(0)] public float f; [FieldOffset(0)] public double d; [FieldOffset(0)] public IntPtr l; }
public static class AndroidJNI {
  public static readonly List<string> Log=new(); public static int LocalRefs, GlobalRefs, NotReady=0; static readonly List<string> methods=new(){""}; static readonly List<string> strings=new(){""}; static int loaded; public static bool Refuse;
  public static IntPtr FindClass(string n){ if(n!="android/media/SoundPool") return IntPtr.Zero; LocalRefs++; return (IntPtr)77; }
  static readonly HashSet<string> Known=new(){"<init>(III)V","load(Ljava/lang/String;I)I","play(IFFIIF)I","stop(I)V","setVolume(IFF)V","release()V"};
  public static IntPtr GetMethodID(IntPtr c,string n,string s){ if(c!=(IntPtr)77||!Known.Contains(n+s)) return IntPtr.Zero; methods.Add(n); return (IntPtr)(methods.Count-1); }
  public static IntPtr NewObject(IntPtr c,IntPtr m,Il2CppStructArray<jvalue> a){ Log.Add($"new {a.Items[0].i},{a.Items[1].i},{a.Items[2].i}"); LocalRefs++; return (IntPtr)500; }
  public static IntPtr NewGlobalRef(IntPtr o){ GlobalRefs++; return (IntPtr)900; } public static void DeleteGlobalRef(IntPtr o){ GlobalRefs--; }
  public static void DeleteLocalRef(IntPtr o){ LocalRefs--; }
  public static IntPtr NewStringUTF(string s){ LocalRefs++; strings.Add(s); return (IntPtr)(strings.Count-1); }
  public static IntPtr ExceptionOccurred()=>IntPtr.Zero; public static void ExceptionClear(){}
  public static int CallIntMethod(IntPtr o,IntPtr m,Il2CppStructArray<jvalue> a){ if(o!=(IntPtr)900) throw new Exception("bad object"); var n=methods[(int)m]; var v=a.Items;
    if(n=="load"){ if(!System.IO.File.Exists(strings[(int)v[0].l])) return 0; return ++loaded; }
    if(n=="play"){ if(Refuse||NotReady-->0) return 0; Log.Add($"play {v[0].i} {v[1].f:F2} {v[2].f:F2} {v[3].i} {v[4].i} {v[5].f:F2}"); return 40; } throw new Exception(n); }
  public static void CallVoidMethod(IntPtr o,IntPtr m,Il2CppStructArray<jvalue> a){ if(methods[(int)m]=="setVolume"){ Log.Add($"volume {a.Items[0].i} {a.Items[1].f:F2} {a.Items[2].f:F2}"); return; } Log.Add(methods[(int)m]+(a.Items.Length>0?" "+a.Items[0].i:"")); }
}}
