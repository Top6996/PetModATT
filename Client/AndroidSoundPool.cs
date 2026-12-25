using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace PetModATT.Client
{
    // Unity supplies the JNI bridge to Android. All sound decoding and playback belong to SoundPool.
    // Keep generated headset types out of the mod's assembly references.
    internal sealed class AndroidSoundPool : ISoundOutput
    {
        private readonly Type jni;
        private readonly Type valueType;
        private readonly MethodInfo callInt, callVoid;
        private readonly Dictionary<string, int> samples = new();
        private IntPtr pool, load, play, stop, release, volume;
        private int stream;
        private float level;
        private int speaker;

        public string Name => "Android SoundPool";
        public Exception Failure => null;

        public AndroidSoundPool()
        {
            jni = Type.GetType("UnityEngine.AndroidJNI, UnityEngine.AndroidJNIModule", true);
            valueType = jni.Assembly.GetType("UnityEngine.jvalue", true);
            callInt = FindCall("CallIntMethod");
            callVoid = FindCall("CallVoidMethod");
            Create();
        }

        private MethodInfo FindCall(string name) =>
            jni.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(method =>
                method.Name == name && method.GetParameters().Length == 3 && IsBuffer(method.GetParameters()[2].ParameterType))
                ?? throw new MissingMethodException(jni.FullName, name);

        private bool IsBuffer(Type type)
        {
            var managed = valueType.MakeArrayType();
            return type == managed || type.GetConstructor(new[] { managed }) != null;
        }

        private object Arguments(MethodInfo method, params object[] values)
        {
            // IL2CPP expects an Il2CppStructArray<jvalue> instead of the managed jvalue[].
            var args = Array.CreateInstance(valueType, values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                string field = values[i] switch
                {
                    int => "i",
                    float => "f",
                    IntPtr => "l",
                    _ => throw new ArgumentException("Unexpected JNI argument type.")
                };
                var value = Activator.CreateInstance(valueType);
                valueType.GetField(field).SetValue(value, values[i]);
                args.SetValue(value, i);
            }
            var type = method.GetParameters()[2].ParameterType;
            return type.IsArray ? args : Activator.CreateInstance(type, new object[] { args });
        }

        private object Invoke(string name, params object[] args) =>
            jni.InvokeMember(name, BindingFlags.InvokeMethod | BindingFlags.Static | BindingFlags.Public, null, null, args);

        private void Check(string operation)
        {
            var exception = (IntPtr)Invoke("ExceptionOccurred");
            if (exception == IntPtr.Zero) return;
            Invoke("ExceptionClear");
            Invoke("DeleteLocalRef", exception);
            throw new InvalidOperationException("Android exception during " + operation);
        }

        private IntPtr Handle(string name, params object[] args)
        {
            var result = (IntPtr)Invoke(name, args);
            Check(name);
            return result != IntPtr.Zero ? result : throw new InvalidOperationException(name + " returned null.");
        }

        private void Create()
        {
            var type = Handle("FindClass", "android/media/SoundPool");
            try
            {
                IntPtr Method(string name, string signature) => Handle("GetMethodID", type, name, signature);
                // Up to three local effects on STREAM_MUSIC (3). The three-int constructor needs no Activity.
                var constructor = Method("<init>", "(III)V");
                load = Method("load", "(Ljava/lang/String;I)I");
                play = Method("play", "(IFFIIF)I");
                stop = Method("stop", "(I)V");
                volume = Method("setVolume", "(IFF)V");
                release = Method("release", "()V");
                var create = FindCall("NewObject");
                var instance = Handle("NewObject", type, constructor, Arguments(create, 3, 3, 0));
                try { pool = Handle("NewGlobalRef", instance); }
                finally { Invoke("DeleteLocalRef", instance); }
            }
            finally { Invoke("DeleteLocalRef", type); }
        }

        public void Load(string sound, string path)
        {
            var filename = Handle("NewStringUTF", path);
            try
            {
                int id = Call(load, filename, 1);
                if (id <= 0) throw new InvalidOperationException("SoundPool rejected " + sound);
                samples[sound] = id;
            }
            finally { Invoke("DeleteLocalRef", filename); }
        }

        private int Call(IntPtr method, params object[] args)
        {
            var id = (int)callInt.Invoke(null, new object[] { pool, method, Arguments(callInt, args) });
            Check(method == play ? "SoundPool.play" : "SoundPool.load");
            return id;
        }

        public bool Play(string sound, float gain, float rate, int pet, SoundPlace place)
        {
            // Zero means Android is still decoding the file.
            level = gain;
            speaker = pet;
            place.Volumes(gain, out float left, out float right);
            int id = Call(play, samples[sound], left, right, 1, 0, rate);
            if (id == 0) return false;
            stream = id;
            return true;
        }

        public void Place(int pet, SoundPlace place)
        {
            if (stream == 0 || pet != speaker) return;
            place.Volumes(level, out float left, out float right);
            callVoid.Invoke(null, new object[] { pool, volume, Arguments(callVoid, stream, left, right) });
            Check("SoundPool.setVolume");
        }

        public void Stop()
        {
            if (stream == 0) return;
            callVoid.Invoke(null, new object[] { pool, stop, Arguments(callVoid, stream) });
            stream = 0;
            Check("SoundPool.stop");
        }

        public void Dispose()
        {
            if (pool == IntPtr.Zero) return;
            try
            {
                callVoid.Invoke(null, new object[] { pool, release, Arguments(callVoid) });
                Check("SoundPool.release");
            }
            finally
            {
                Invoke("DeleteGlobalRef", pool);
                pool = IntPtr.Zero;
            }
        }
    }
}
