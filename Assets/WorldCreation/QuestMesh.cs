#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using Map = System.Collections.Generic.Dictionary<string,object>;
using Items = System.Collections.Generic.List<object>;

namespace WorldCreation
{
    internal interface IKeySlot
    {
        bool Save(string value);
        bool Remove();
        string Load();
    }

    internal interface IResponseLines
    {
        // One SSE line, or null while waiting. Dispose cancels the request.
        IEnumerable<string> Post(string prompt);
        void Report(Dictionary<string,object> response);
    }

    internal interface IMeshDiagnostics
    {
        void Trace(string stage, Map details);
    }

    internal sealed class QuestMesh : IMeshSource
    {
        readonly string prompt;
        readonly IResponseLines transport;
        readonly GeneratedWinding winding = new GeneratedWinding();
        readonly int[] minimum = {500,500,500}, maximum = {-500,-500,-500}, translation = new int[3];
        internal int Reoriented { get; private set; }
        bool used, solid;
        string surface;
        int seq, vertices, triangles;
        internal QuestMesh(string text, IResponseLines source) { prompt = text; transport = source; }
        static void Check(bool value, string reason = "Invalid response data")
        {
            if (!value) throw new FormatException(reason);
        }
        static object Get(object obj,string key) =>
            obj is Map map && map.TryGetValue(key,out object v) ? v : null;
        static string Str(object obj,string key) => Get(obj,key) as string;
        static object Single(object obj)
        {
            Check(obj is Items a && a.Count == 1,"Expected one text item");
            return ((Items)obj)[0];
        }
        static int Int(object value)
        {
            Check(value is int,"Integer required");
            return (int)value;
        }
        static int[] Triples(object obj,int max)
        {
            Check(obj is Items a && a.Count <= max,"Batch limit");
            var rows = (Items)obj;
            var result = new int[rows.Count*3];
            int j = 0;
            foreach (var row in rows)
            {
                Check(row is Items triple && triple.Count == 3,"Expected triples");
                foreach (var val in (Items)row)
                {
                    result[j++] = Int(val);
                }
            }
            return result;
        }
        void Trace(string stage,SceneRequest request,object detail)
        {
#if UNITY_EDITOR_WIN || DEVELOPMENT_BUILD || QUEST_PROBE
            if (transport is IMeshDiagnostics diagnostics)
                diagnostics.Trace(stage,new Map {{"id",request.requestId},{"seq",seq},{"data",detail}});
#endif
        }

        // Fit a small origin error by translation alone. Never clamp individual
        // coordinates or resize the object. All accepted local points stay within
        // the original 800 mm box. The request cannot specify this correction.
        int[] Fit(int[] points,SceneRequest request)
        {
            for (int i=0;i<points.Length;i++)
            {
                int axis=i%3, value=points[i];
                if (value < -500 || value > 500)
                    throw new FormatException($"Coordinate range / seq {seq} vertex {vertices-points.Length/3+i/3} {"XYZ"[axis]}={value} mm exceeds correction limit");
                minimum[axis]=Math.Min(minimum[axis],value);
                maximum[axis]=Math.Max(maximum[axis],value);
                if (maximum[axis]-minimum[axis]>800)
                    throw new FormatException($"Coordinate range / seq {seq} vertex {vertices-points.Length/3+i/3} {"XYZ"[axis]} span {minimum[axis]}..{maximum[axis]} mm exceeds 800 mm");
            }
            int[] delta=null;
            for (int axis=0;axis<3;axis++)
            {
                int shift=maximum[axis]>400 ? 400-maximum[axis] : Math.Max(0,-400-minimum[axis]);
                if (shift==translation[axis]) continue;
                delta ??= new int[3];
                delta[axis]=shift-translation[axis];
                translation[axis]=shift;
                Trace("fit",request,$"{"XYZ"[axis]} range {minimum[axis]}..{maximum[axis]} mm / total shift {shift} mm");
            }
            for (int i=0;i<points.Length;i++) points[i]+=translation[i%3];
            Check(points.All(n=>n>=-400 && n<=400),"Coordinate range after fit");
            return delta;
        }

        MeshChunk Batch(string line,SceneRequest request)
        {
            try { return Prepare(line,request); }
            catch (FormatException e)
            {
                Trace("rejection",request,e.Message);
                throw;
            }
        }
        MeshChunk Prepare(string line,SceneRequest request)
        {
            Check(line.Length > 0 && line.Length <= 4096,"Batch length");
            var m = MeshJson.Parse(line);
            Check(m.Count == (seq==0 ? (m.ContainsKey("surface") ? 6 : 5) : 4) && Int(Get(m,"seq")) == seq && Get(m,"last") is bool,"Batch schema/order");
            if (seq==0)
            {
                Check(Get(m,"solid") is bool,"First batch requires solid true or false");
                solid=(bool)m["solid"];
                surface=m.TryGetValue("surface",out object supplied)
                    ? SurfacePalette.Validate(supplied as string) : SurfacePalette.Infer(prompt);
            }
            bool last = (bool)Get(m,"last");
            Check(seq < 16 && (last ? seq > 0 : seq < 15),"Need 2-16 batches");
            var points = Triples(Get(m,"v"),32);
            var faces = Triples(Get(m,"f"),64);
            // Log only the typed record with allowlisted surface, never raw deltas, prompts,
            // arbitrary fields or request headers. Preserve the pre-repair ordering.
            Trace("batch",request,m);
            vertices += points.Length/3;
            triangles += faces.Length/3;
            Check(faces.Length > 0 && vertices <= 192 && triangles <= 384,"Geometry budget");
            var shift=Fit(points,request);
            for (int i=0;i<faces.Length;i++)
                if (faces[i]<0 || faces[i]>=vertices)
                {
                    int t=i/3*3;
                    throw new FormatException($"Index range / seq {seq} triangle {i/3} " +
                        $"[{faces[t]},{faces[t+1]},{faces[t+2]}] with {vertices} vertices");
                }
            Reoriented += winding.Orient(faces,seq,detail=>Trace("winding",request,detail));
            var chunk = new MeshChunk {
                id = "ai_" + request.requestId.Substring(0,16), requestId = request.requestId,
                revision = request.revision, sequence = seq, final = last, generated=true, solid=solid,
                surface = seq == 0 ? surface : null,
                color = seq == 0 ? (surface=="plain" ? "72BFD9" : "FFFFFF") : null,
                pose = seq == 0 ? new float[]{0,0,1.25f,0,0,0,1,1,1} : null,
                points = Array.ConvertAll(points,n => n/1000f), faces = faces, previewTranslationMm=shift
            };
            seq++;
            return chunk;
        }
        static void Failure(string kind,Map ev)
        {
            if (kind == "response.incomplete")
            {
                var reason = Str(Get(Get(ev,"response"),"incomplete_details"),"reason");
                throw new FormatException(reason == "max_output_tokens" ? "Incomplete / token limit" :
                    reason == "content_filter" ? "Incomplete / content filter" : "Incomplete response");
            }
            if (kind == "response.failed" || kind == "error")
            {
                var error = kind == "error" ? Get(ev,"error") ?? ev : Get(Get(ev,"response"),"error");
                var code = Str(error,"code") ?? Str(error,"type");
                if (code == "insufficient_quota") throw new FormatException("Check API quota and billing");
                if (code == "invalid_api_key") throw new FormatException("Provider rejected API key");
                if (code == "model_not_found") throw new FormatException("Check model access");
                if (code == "invalid_request_error" || code == "unsupported_parameter" || code == "unsupported_value")
                    throw new FormatException("Request rejected / see Console");
                throw new FormatException(code == "rate_limit_exceeded" ? "Provider rate limit" :
                    code == "server_error" ? "Provider server error" :
                    kind == "error" ? "Provider stream error" : "Provider response failed");
            }
            if (kind == "response.refusal.delta" || kind == "response.refusal.done" ||
                Str(Get(ev,"part"),"type") == "refusal") throw new FormatException("Provider refusal");
        }

        public IEnumerator<MeshChunk> Open(SceneRequest request)
        {
            Check(!used && request.prompt == prompt,"New review required");
            used = true;
            Check(!string.IsNullOrWhiteSpace(prompt) && prompt.Length <= 600 &&
                !prompt.Any(char.IsControl) && Encoding.UTF8.GetByteCount(prompt)<=1600,"Use 1-600 characters");
            Check(request.objects.Length < 24 && request.objects.Sum(o=>o.vertices) <= 12000-192 &&
                  request.objects.Sum(o=>o.triangles) <= 16000-384,"Scene budget");
            MeshChunk final=null;
            foreach(var record in Records(transport,prompt))
            {
                if(record==null) { yield return null; continue; }
                Check(final==null,"Extra or invalid text");
                var chunk=Batch(record,request);
                if(chunk.final) final=chunk;
                else yield return chunk;
            }
            Check(final!=null,"Missing final batch");
            yield return final;
        }

        // Shared Responses envelope. Normal iterator exhaustion requires confirmed completion.
        internal static IEnumerable<string> Records(IResponseLines transport,string prompt,int limit=24576)
        {
            string name = null, data = null, item = null;
            int previous = -1, count = 0, bytes = 0, start = 0;
            bool done = false;
            var text = new StringBuilder();
            foreach (string line in transport.Post(prompt))
            {
                if (line == null) { yield return null; continue; }
                int size = Encoding.UTF8.GetByteCount(line)+1;
                bytes += size;
                Check(size <= 65536 && bytes <= 2097152,"Stream limit");
                if (line.Length != 0)
                {
                    if (line[0] == ':') continue;
                    if (line.StartsWith("event:",StringComparison.Ordinal) && name == null)
                        name = line.Substring(6).Trim();
                    else if (line.StartsWith("data:",StringComparison.Ordinal) && data == null)
                        data = line.Substring(5).Trim();
                    else throw new FormatException("Unsupported SSE field");
                    continue;
                }
                if (data == null) { name = null; continue; }
                Check(++count <= 8192,"Event limit");
                var ev = MeshJson.Parse(data);
                string kind = Str(ev,"type");
                Check(kind != null && (name == null || name == kind),"Event mismatch");
                data = name = null;
                if (kind == "error" || kind == "response.failed" || kind == "response.incomplete" ||
                    kind == "response.completed" || kind == "response.refusal.done" ||
                    kind == "response.refusal.delta") transport.Report(ev);
                Failure(kind,ev);
                int number = Int(Get(ev,"sequence_number"));
                Check(number >= 0 && (previous < 0 || number == previous+1),"Event order");
                previous = number;
                switch (kind)
                {
                    // Reasoning metadata is not geometry. Never append it to text.
                    case "response.reasoning_text.delta": case "response.reasoning_text.done":
                    case "response.reasoning_summary_part.added": case "response.reasoning_summary_part.done":
                    case "response.reasoning_summary_text.delta": case "response.reasoning_summary_text.done": break;
                    case "response.created": case "response.queued": case "response.in_progress":
                    case "response.output_item.added": case "response.output_item.done":
                    case "response.content_part.added": case "response.content_part.done": break;
                    case "response.output_text.delta": case "response.output_text.done":
                        item ??= Str(ev,"item_id");
                        Check(!done && !string.IsNullOrEmpty(item) && Str(ev,"item_id")==item &&
                            Int(Get(ev,"content_index"))==0,"Text stream changed");
                        if (kind == "response.output_text.done")
                        {
                            Check(text.Length > 0 && Str(ev,"text")==text.ToString(),"Text mismatch");
                            done = true;
                            break;
                        }
                        var delta = Str(ev,"delta");
                        Check(delta != null && text.Length + delta.Length <= limit,"Output text limit");
                        foreach (char ch in delta)
                        {
                            Check(ch < 128,"Extra or invalid text");
                            text.Append(ch);
                            if (ch != '\n') { Check(text.Length-start <= 4096,"Batch length"); continue; }
                            yield return text.ToString(start,text.Length-1-start);
                            start = text.Length;
                        }
                        break;
                    case "response.completed":
                        var response = Get(ev,"response");
                        Check(done && Str(response,"status")=="completed" && Get(response,"error")==null &&
                            Get(response,"incomplete_details")==null,"Unconfirmed completion");
                        var output = Get(response,"output") as Items;
                        Check(output!=null && output.Count>0 && output.Count<=16,"Invalid response items");
                        object message = null;
                        foreach (var entry in output)
                        {
                            if (Str(entry,"type")=="reasoning") continue;
                            Check(message==null && Str(entry,"type")=="message","Unexpected response item");
                            message=entry;
                        }
                        Check(message!=null && (Get(message,"phase")==null || Str(message,"phase")=="final_answer"),
                            "Expected one final message");
                        var content = Single(Get(message,"content"));
                        Check(Str(message,"type")=="message" && Str(message,"role")=="assistant" &&
                            Str(message,"status")=="completed" && Str(message,"id")==item &&
                            Str(content,"type")=="output_text" && Str(content,"text")==text.ToString(),
                            "Final text mismatch");
                        if (start < text.Length) yield return text.ToString(start,text.Length-start);
                        yield break;
                    default: throw new FormatException(kind.StartsWith("response.reasoning",StringComparison.Ordinal)
                        ? "Unsupported reasoning event" : kind == "response.output_text.annotation.added"
                        ? "Unsupported text annotation" : "Unsupported streaming event");
                }
            }
            throw new FormatException("Stream disconnected");
        }
    }
}
#endif
