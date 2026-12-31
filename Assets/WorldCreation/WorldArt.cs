#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        readonly List<ImageJob> pictures=new();
        readonly List<Texture2D> tiles=new();
        Func<WorldActions.Step,ImageJob> imageFactory;
        string artIssue;
        bool allRecords;
        internal bool WaitingForImages=>allRecords && pictures.Any(p=>!p.Settled);
        internal double FirstActionSeconds {get;private set;}
        internal double RequestSeconds {get;private set;}
        internal int SessionTriangles=>current==null?0:current.meshes.Sum(m=>m.vertexCount)/3;
        internal int SessionDrawSlots=>current==null?0:current.meshes.Sum(m=>m.subMeshCount);
#if UNITY_EDITOR_WIN
        internal Action<ImageJob> CaptureImage;
        internal Action<string> CaptureLine;
        IEnumerable<string> Capture(IEnumerable<string> records)
        {
            foreach(var line in records){ if(line!=null)CaptureLine?.Invoke(line);yield return line; }
        }
#endif
        internal bool ReplayDesign(IEnumerable<string> lines,Func<WorldActions.Step,ImageJob> images)
        {
            if(Busy || current==null)return false;
            imageFactory=images;
            requestText="Show me the saved design.";
            return StartSteps(lines,regions.ToDictionary(p=>p.Key,p=>p.Value.description),true,true);
        }
        void BeginPicture(WorldActions.Step s)
        {
            if(imageFactory==null || pictures.Count>=2 || pictures.Any(p=>p.Spec.Name==s.Name))
                throw new FormatException("Image source unavailable");
            if(s.Name=="tile" && tiles.Count>=6)throw new FormatException("Texture memory budget");
            pictures.Add(imageFactory(s));
            Status="Creating artwork";
        }
        void BindImage(ImageJob job)
        {
            var s=job.Spec;
            if(s.Name=="sky")
            {
                if(!current.sky)throw new FormatException("No sky material");
                nextSky=job.Image;
                previousBackground=RenderSettings.skybox;
                current.sky.SetTexture("_Panorama",nextSky);
                RenderSettings.skybox=current.sky;
            }
            else
            {
                var destinations=new List<Material>();
                foreach(string target in s.Targets)
                {
                    Material mat=null;
                    if(target=="@floor")mat=nextFloor?.Material;
                    else
                    {
                        int dot=target.IndexOf('.');
                        if(pendingBuilds.TryGetValue(target.Substring(0,dot),out var b))
                        {
                            int index=b.Design.Parts.FindIndex(p=>p.Id==target.Substring(dot+1));
                            if(index>=0)mat=b.Slots[index];
                        }
                        else mat=changes.FirstOrDefault(c=>c.command.Target==target)?.preview;
                    }
                    if(!mat)throw new FormatException("Texture needs an edited surface");
                    destinations.Add(mat);
                }
                foreach(var mat in destinations){mat.SetTexture("_BaseMap",job.Image);mat.SetTexture("_EmissionMap",job.Image);}
            }
            actionSummary.Add("image "+s.Name);
            targets.Add(s.Id);descriptions.Add(s.Name=="sky"?"Generated a panorama":"Textured "+s.Targets.Length+" surfaces");
#if UNITY_EDITOR_WIN
            CaptureImage?.Invoke(job);
#endif
            if(s.Name=="sky")job.Image=null;
        }
        bool PicturesComplete()
        {
            foreach(var job in pictures)
            {
                if(job.Settled)continue;
                try
                {
                    if(!job.Poll())continue;
                    BindImage(job);
                    return false; // decode at most one image per frame
                }
                catch(Exception e)
                {
                    job.Settled=true;
                    job.Dispose();
                    artIssue=e is FormatException && e.Message.StartsWith("Image HTTP ")?e.Message:"Image unavailable";
                    Debug.LogWarning("[World art] "+artIssue);
                }
            }
            return pictures.All(p=>p.Settled);
        }
        void FinishPictures(bool commit)
        {
            foreach(var picture in pictures)
            {
                if(commit && picture.Image){tiles.Add(picture.Image);picture.Image=null;}
                picture.Dispose();
            }
            pictures.Clear();
            imageFactory=null;
            artIssue=null;
            allRecords=false;
            PruneTiles();
        }
        void PruneTiles()
        {
            for(int i=tiles.Count-1;i>=0;i--)
            {
                var tile=tiles[i];
                if(floor!=null && floor.Material.GetTexture("_BaseMap")==tile ||
                    current!=null && current.finishes.Any(m=>m && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")==tile))continue;
                if(reliefCache.TryGetValue(tile,out var map)){Destroy(map);reliefCache.Remove(tile);}
                Destroy(tile);tiles.RemoveAt(i);
            }
        }
    }
}
#endif
