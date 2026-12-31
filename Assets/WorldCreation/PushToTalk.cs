namespace WorldCreation
{
    // Only a deliberate press after observing a released controller can own a request.
    // A lost tracking sample must never be interpreted as release-to-send.
    internal sealed class PushToTalk
    {
        // Captions are display-only. Only the recognizer's final result can
        // advance the state machine. Preserve whole UTF-16 pairs at page edges.
        internal static string Caption(string text,float elapsed)
        {
            if(string.IsNullOrWhiteSpace(text)) return "";
            var clean=text.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();
            const int width=66;
            if(clean.Length<=width)return clean;
            int offset=elapsed<0 ? clean.Length-width : System.Math.Min(clean.Length-width,(int)(elapsed/3)*width);
            if(char.IsLowSurrogate(clean[offset]))offset++;
            int end=System.Math.Min(clean.Length,offset+width);
            if(char.IsHighSurrogate(clean[end-1]))end--;
            return (offset>0?"…":"")+clean.Substring(offset,end-offset)+(end<clean.Length?"…":"");
        }
        float hold;
        internal bool Confirming=>hold>0;
        internal bool CancelPressed(bool down,float delta)
        {
            if(!down || !Editing){hold=0;return down;}
            hold+=System.Math.Min(.1f,delta);
            return hold>=.75f;
        }
        internal enum Step { None, Record, FinishSpeech, Edit, Apply, Cancel }
        internal static bool Audible(float[] samples)
        {
            // Ignore muted devices and isolated digital clicks. This is not speech detection.
            int count=0;
            foreach(float s in samples)
                if(System.Math.Abs(s)>.001f && ++count>=32) return true;
            return false;
        }
        enum Phase { Idle, Recording, Transcribing, Editing }
        Phase phase;
        bool ready;
        internal bool Active => phase!=Phase.Idle;
        internal bool Editing => phase==Phase.Editing;
        internal void Reset() { phase=Phase.Idle; ready=false; hold=0; }

        internal Step Tick(bool connected,bool held,bool cancel,bool available,
            bool recording,bool transcribing,bool hasTranscript,
            bool editing,bool reviewing,bool partial,bool canKeep)
        {
            bool pressed=connected && ready && held;
            ready=connected && !held && !cancel;
            if((!connected && !Editing) || cancel)
            {
                bool discard=Active;
                if(discard) Reset();
                return discard ? Step.Cancel : Step.None;
            }
            switch(phase)
            {
                case Phase.Idle:
                    if(!pressed || !available) break;
                    phase=Phase.Recording;
                    return Step.Record;
                case Phase.Recording:
                    if(!recording) { Reset(); break; } // permission, timeout, mic failure
                    if(held) break;
                    phase=Phase.Transcribing;
                    return Step.FinishSpeech;
                case Phase.Transcribing:
                    if(transcribing) break;
                    if(!hasTranscript) { Reset(); break; }
                    phase=Phase.Editing;
                    return Step.Edit;
                case Phase.Editing:
                    if(reviewing)
                    {
                        if(!canKeep || (partial && !pressed)) break;
                        Reset();
                        return Step.Apply;
                    }
                    if(!editing) Reset();
                    break;
            }
            return Step.None;
        }
    }
}
