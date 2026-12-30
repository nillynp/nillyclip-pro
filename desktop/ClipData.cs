using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace NillyClipPro
{
    internal sealed partial class ClipStore : IDisposable
    {
        private readonly ClipProfile profile;
        private readonly bool temporary;
        private readonly Dictionary<string,byte[]> cache = new Dictionary<string,byte[]>();
        private bool damaged;
        internal bool Error {get{return damaged;}}
        private readonly byte[] VaultEntropy;
        public ClipStore(string customDir) : this(customDir,null) {}
        public ClipStore(string customDir,ClipProfile owner) {
            profile=owner;
            string root=profile==null ? customDir : profile.Root;
            temporary=string.IsNullOrEmpty(root);
            DataDir=root??"";
            string scope=profile!=null ? profile.Scope : "isolated-test";
            VaultEntropy=Encoding.UTF8.GetBytes("NillyClipPro::v2::"+scope);
            ImgDir=Path.Combine(DataDir,"img");
            HistoryPath=Path.Combine(DataDir,"history.dat");
            PinnedPath=Path.Combine(DataDir,"pinned.dat");
            VaultPath=Path.Combine(DataDir,"vault.dpapi");
            PinPath=Path.Combine(DataDir,"vault_pin.dpapi");
            if(!temporary) {
                try {Directory.CreateDirectory(ImgDir);}
                catch(IOException){damaged=true;}catch(UnauthorizedAccessException){damaged=true;}
            }
        }
        private void CheckScope(){
            if(profile!=null && (profile.Expired || profile.ReloadProfile))throw new UnauthorizedAccessException();
        }
        private byte[] ReadBlob(string path){
            CheckScope();
            if(temporary){byte[] data;return cache.TryGetValue(path,out data)?data:null;}
            try{return File.ReadAllBytes(path);}catch(FileNotFoundException){return null;}
        }
        private void WriteBlob(string path,byte[] blob) {
            CheckScope();
            if(damaged)throw new InvalidDataException();
            if(temporary){
                byte[] prev;
                if(cache.TryGetValue(path,out prev))Array.Clear(prev,0,prev.Length);
                if(blob==null)cache.Remove(path);else cache[path]=blob;
            }else if(blob==null)File.Delete(path);
            else ClipProfile.WriteAtomic(path,blob);
        }
        private byte[] Purpose(string path){
            return Encoding.UTF8.GetBytes(Convert.ToBase64String(VaultEntropy)+"|"+Path.GetFileName(path));
        }
        private void Protect(string path,byte[] data){
            try { WriteBlob(path,ProtectedData.Protect(data,Purpose(path),DataProtectionScope.CurrentUser)); }
            finally {Array.Clear(data,0,data.Length);}
        }
        private byte[] ReadPrivate(string path){
            var blob=ReadBlob(path);
            if(blob==null)return null;
            return ProtectedData.Unprotect(blob,Purpose(path),DataProtectionScope.CurrentUser);
        }
        private void SaveList(string path,List<ClipEntry> list){
            if(temporary)return;
            try {Protect(path, Encoding.UTF8.GetBytes(SerializeEntries(list)));}
            catch(Exception){damaged=true;}
        }
        private void LoadList(string path,List<ClipEntry> target){
            if(temporary)return;
            try{
                byte[] data=ReadPrivate(path);if(data==null)return;
                try{DeserializeEntries(Encoding.UTF8.GetString(data),target);}
                finally{Array.Clear(data,0,data.Length);}
            }catch(Exception){damaged=true;}
        }
        private string Picture(string name){
            if(!System.Text.RegularExpressions.Regex.IsMatch(name??"", @"\Aclip_[a-f0-9]{10}\.png\z"))throw new InvalidDataException();
            return Path.Combine(ImgDir,name);
        }
        internal void SaveImage(string name,Image img){
            using(var ms=new MemoryStream()){
                img.Save(ms,ImageFormat.Png);
                if(temporary){
                    long total=ms.Length;
                    foreach(var b in cache.Values)total+=b.Length;
                    if(total>64L*1024*1024)throw new IOException();
                }
                Protect(Picture(name),ms.ToArray());
            }
        }
        internal Bitmap ReadImage(string name){
            var bytes=ReadPrivate(Picture(name));if(bytes==null)return null;
            try{
                using(var ms=new MemoryStream(bytes))
                using(var image=Image.FromStream(ms))return new Bitmap(image);
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
        private void PurgeUnused(HashSet<string> used){
            if(damaged)return;
            CheckScope();
            if(temporary){
                foreach(string key in new List<string>(cache.Keys))
                    if(key.EndsWith(".png")&&!used.Contains(Path.GetFileName(key)))WriteBlob(key,null);
            }else{
                foreach (string f in Directory.GetFiles(ImgDir, "clip_*.png"))
                    if(!used.Contains(Path.GetFileName(f)))WriteBlob(Picture(Path.GetFileName(f)),null);
            }
        }
        public void Dispose(){
            LockVault();
            History.Clear(); Pinned.Clear(); Vault.Clear();
            foreach(var b in cache.Values)Array.Clear(b,0,b.Length);
            cache.Clear();
        }
    }
}
