using UnityEngine;

namespace CastleFight {
// Short, original cadences. Separate clock from the paused game, no streamed audio.
internal static class LegendScore {
    internal const int Rate=24000;
    static readonly int[] Roots={2,0,5,7,1,3,0,2,6,9,4,7,10,1,5,2,0,3};
    static readonly int[] Calls={7,3,10,9,6,12,5,1,8,7,10,4,9,3,2,5,7,12};
    static readonly float[] wave=Table();
    static float[] Table(){
        var data=new float[4096];
        for(int i=0;i<data.Length;i++)data[i]=Mathf.Sin(i*Mathf.PI/2048);
        return data;
    }
    static float Sin(float turns)=>wave[(int)(turns*4096)&4095];
    // PCM16 mono, 24 kHz. First choral phrase from PcMenuMusic (4.12–7.04 s).
    static byte[] choir;
    static void AddChoir(float[] notes){
        if(choir==null){
            var clip=Resources.Load<TextAsset>("LegendChoir");
            if(clip)choir=clip.bytes;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            else {
                try { choir=System.IO.File.ReadAllBytes(System.IO.Path.Combine(Application.streamingAssetsPath,"Frontend","LegendChoir.bytes")); }
                catch(System.IO.IOException){choir=System.Array.Empty<byte>();}
                catch(System.UnauthorizedAccessException){choir=System.Array.Empty<byte>();}
            }
#else
            else return;
#endif
        }
        // Place the opening consonant on the 0.93 s reveal hit, in the same clip
        // as the fanfare so reconnecting players always hear the correct offset.
        int offset=(int)(.84f*Rate);
        int count=Mathf.Min(notes.Length-offset,choir.Length/2);
        for(int i=0;i<count;i++){
            float voice=(short)(choir[2*i]|choir[2*i+1]<<8)/32768f;
            float duck=Mathf.Clamp01(Mathf.Min(i/1900f,(count-i)/9400f));
            notes[i+offset]=Mathf.Clamp(notes[i+offset]*(1-.79f*duck)+voice*1.32f,-.98f,.98f);
        }
    }
    internal static float[] Compose(int race){
        var buffer=new float[Mathf.RoundToInt(Rate*HumanMatch.LegendSeconds)];
        float tonic=49*Mathf.Pow(2,Roots[race]/12f);
        void Horn(float start,float length,int note,float level,float rise=.075f){
            int offset=(int)(start*Rate),count=Mathf.Min((int)(length*Rate),buffer.Length-offset);
            float pitch=tonic*Mathf.Pow(2,note/12f);
            for(int i=0;i<count;i++){
                float t=i/(float)Rate,p=t*pitch+.016f*Sin(t*4.8f);
                float body=Sin(p)+.54f*Sin(p*1.996f)+.29f*Sin(p*3)+.18f*Sin(p*4.005f)+.11f*Sin(p*5);
                float envelope=Mathf.Min(1,t/rise)*Mathf.Min(1,(length-t)/.32f);
                buffer[offset+i]+=level*envelope*(.75f*body+.25f*Sin(p*1.007f));
            }
        }
        var noise=new System.Random(814+race);
        void Drum(float start,float power){
            float decay=1,sub=1,p=0,air=0;
            for(int i=(int)(start*Rate);i<buffer.Length&&sub>.002f;i++){
                p+=(47+109*decay)/Rate;
                air=.67f*air+.33f*((float)noise.NextDouble()*2-1);
                buffer[i]+=power*(sub*Sin(p)+air*(decay+.17f*sub));
                decay*=.9986f;sub*=.99978f;
            }
        }
        Drum(0,.39f);Drum(.49f,.23f);Drum(.70f,.25f);Drum(.93f,.59f);Drum(2.42f,.41f);
        Horn(0,1.08f,0,.19f);Horn(.06f,.67f,12,.14f);
        Horn(.35f,.48f,12+Calls[race],.13f);Horn(.64f,.41f,19,.16f);
        Horn(.92f,2.88f,0,.18f);Horn(.92f,2,12,.165f);Horn(.94f,2.71f,19,.116f);
        Horn(.94f,1.31f,24,.14f);Horn(1.63f,1,24+Calls[race],.079f,.19f);
        Horn(2.4f,1.37f,24,.11f);Horn(2.4f,1.33f,31,.064f);
        Horn(.7f,3.18f,24+(race==4||race==7||race==8||race==13?3:4),.065f,.60f);
        for(int i=0;i<buffer.Length;i++){
            float v=buffer[i]+(i>=3433?.24f*buffer[i-3433]:0)+(i>=5279?.17f*buffer[i-5279]:0);
            buffer[i]=v/(.83f+.72f*Mathf.Abs(v))*Mathf.Min(1,(buffer.Length-i)/5400f);
        }
        AddChoir(buffer);
        return buffer;
    }
}
}
