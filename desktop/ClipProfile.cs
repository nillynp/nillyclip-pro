using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;
using NillyShellAI;
using NillyHub;

namespace NillyClipPro
{
    public sealed class ClipProfile : IDisposable
    {
        private readonly FileStream _lease;
        private readonly string _owner="";
        public bool ReloadProfile { get; private set; }

        public bool Member {
            get {
                if(_owner=="" || _lease==null || !AccountScope.CanPersist || _owner!=AccountScope.Key) return false;
                string current;
                return HubIdentity.Load(out current)!="" && current==_owner;
            }
        }
        private string ThemePath {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NillyHub","profiles",_owner,"suite.theme"); }
        }
        public void ChangeTheme(){
            Dark=!Dark;
            if(!Member) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
                WriteAtomic(ThemePath,Encoding.ASCII.GetBytes(Dark ? "dark" : "light"));
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        internal static void WriteAtomic(string file, byte[] data) {
            string tmp=Path.Combine(Path.GetDirectoryName(file),Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllBytes(tmp,data);
                if(File.Exists(file)) File.Replace(tmp,file,null);
                else File.Move(tmp,file);
            } finally { if(File.Exists(tmp))File.Delete(tmp); }
        }
        public bool Dark {get;private set;}
        public bool Expired {get{return _owner!="" && !Member;}}
        public string Scope {get{return _owner;}}
        internal string Root {
            get {
                if(Expired)throw new UnauthorizedAccessException();
                return _owner=="" ? null : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NillyClipPro","profiles",_owner);
            }
        }
        public ClipProfile() {
            Dark=true;

            try{ _lease=AccountScope.Open(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),true); }
            catch(IOException){}catch(UnauthorizedAccessException){}
            if(_lease!=null && AccountScope.CanPersist)_owner=AccountScope.Key;
            if(!Member){_owner="";return;}
            try{
                if(File.Exists(ThemePath)) Dark=File.ReadAllText(ThemePath).Trim()!="light";
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        public void Dispose(){if(_lease!=null)_lease.Dispose();}
        private sealed class WindowOwner:IWin32Window {
            public IntPtr Handle {get;set;}
        }
        public void ManageAccount(IntPtr hwnd) {
            var owner=new WindowOwner{Handle=hwnd};
            if(_lease==null) {
                MessageBox.Show(owner,"Ο λογαριασμός δεν είναι διαθέσιμος. Άνοιξε ξανά την εφαρμογή αφού κλείσεις το παράθυρο σύνδεσης της σουίτας.","NillyClip Pro");
                return;
            }
            bool available=false;
            
            try {
                available=AccountScope.Change(_lease,delegate {
                    using(var dialog=new NillyHub.AccountDialog(Dark,1f,HubIdentity.Load(),delegate(string value,string scope){
                        if(value=="")HubIdentity.Forget();else HubIdentity.Remember(value,scope);
                    },HubIdentity.Post)) dialog.ShowDialog(owner);
                    return true;
                });
            } catch(IOException){} catch(UnauthorizedAccessException){}
            string next;
            HubIdentity.Load(out next);
            if(next!=_owner || (next!="" && !Member) ) {
                ReloadProfile=true;

                
                return;
            }
            
            if(!available) MessageBox.Show(owner,"Κλείσε τις άλλες εφαρμογές της σουίτας που χρησιμοποιούν τον λογαριασμό και δοκίμασε ξανά.","NillyClip Pro");
        }
    }
}
