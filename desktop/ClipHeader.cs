using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace NillyClipPro
{
    internal sealed partial class ClipPopupForm
    {
        private ClipProfile profile;
        private Button account;
        private Panel search;
        private bool managing;
        private System.Windows.Forms.Timer expiry;
        internal bool RestartRequested;
        private Color Surface {get{return _dark?Color.FromArgb(30,32,39):Color.White;}}
        private Color Edge {get{return _dark?Color.FromArgb(58,63,76):Color.FromArgb(208,215,226);}}
        private Color Soft {get{return _dark?Color.FromArgb(166,177,196):Color.FromArgb(79,92,113);}}
        private Color Accent {get{return _dark?Color.FromArgb(252,150,31):Color.FromArgb(173,79,0);}}
        private bool Signed {get{return profile!=null && profile.Scope.Length!=0;}}
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,string lp);
        private void NewHeader(){
            _header=new Panel{Dock=DockStyle.Top,Height=60,Width=ClientSize.Width};
            var pic=new PictureBox{Bounds=new Rectangle(16,16,28,28),Image=_logoBmp,SizeMode=PictureBoxSizeMode.Zoom};
            var title=new Label{Bounds=new Rectangle(51,0,157,60),Text="NillyClip Pro",Font=new Font("Segoe UI",11.5f,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
            _btnHide=MkBtn("",30,AkKind.Ghost,AkIcon.Close,delegate{HideAndMask();});
            _btnTheme=MkBtn("",36,AkKind.Secondary,AkIcon.Sun,delegate{ChangeTheme();});
            _btnPause=MkBtn("",36,AkKind.Secondary,AkIcon.Pause,delegate{TogglePause();});
            _btnAdd=MkBtn("Νέο",75,AkKind.Primary,AkIcon.Plus,delegate{OpenAddEntryDialog();});
            account=new Button {FlatStyle=FlatStyle.Flat,Width=57,Height=42,Cursor=Cursors.Hand,AccessibleName="Λογαριασμός Nilly Graphics"};
            account.FlatAppearance.BorderSize=0;
            account.Paint+=delegate(object s,PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                var c=Signed?Accent:Soft;
                using(var brush=new SolidBrush(Surface))g.FillEllipse(brush,4,5,32,32);
                using(var pen=new Pen(c))g.DrawEllipse(pen,4,5,32,32);
                NillyHub.AkDraw.DrawIcon(g,NillyHub.AkIcon.Person,20,21,19,c);
                using(var pen=new Pen(c,1.5f))g.DrawLines(pen,new Point[]{new Point(43,19),new Point(47,23),new Point(51,19)});
            };
            account.Click+=delegate{ShowAccountMenu();};
            _header.Controls.AddRange(new Control[]{account,_btnHide,_btnTheme,_btnPause,_btnAdd,pic,title});
            Action arrange=delegate{
                int right=_header.ClientSize.Width-10;
                _btnHide.SetBounds(right-29,13,29,34);
                account.Location=new Point(right-91,9);
                _btnTheme.SetBounds(right-135,12,36,36);
                _btnPause.SetBounds(right-179,12,36,36);
                _btnAdd.SetBounds(right-262,12,75,36);
                title.Width=Math.Max(0,right-316);
            };
            arrange();_header.Resize+=delegate{arrange();};
            _header.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(Edge))e.Graphics.DrawLine(pen,0,59,_header.Width,59);};
            _btnPause.AccessibleName="Παύση ή συνέχιση καταγραφής";
            _btnHide.AccessibleName="Απόκρυψη";
            _btnTheme.AccessibleName="Αλλαγή θέματος";
        }
        private void InitSearch(){
            _searchBar=new Panel{Dock=DockStyle.Top,Height=55,Padding=new Padding(14,9,14,7)};
            search=new Panel{Dock=DockStyle.Fill,Padding=new Padding(36,9,12,5)};
            _txtSearch=new TextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10f),AccessibleName="Αναζήτηση"};
            _txtSearch.HandleCreated+=delegate{SendMessage(_txtSearch.Handle,0x1501,new IntPtr(1),"Αναζήτηση στην καρτέλα");};
            _txtSearch.GotFocus+=delegate{search.Invalidate();};
            _txtSearch.LostFocus+=delegate{search.Invalidate();};
            search.Paint+=delegate(object s,PaintEventArgs e){
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var outline=IconHelper.RoundRect(.5f,.5f,search.Width-2,search.Height-2,10))
                using(var b=new SolidBrush(_txtSearch.BackColor))
                using(var pen=new Pen(_txtSearch.Focused?Accent:Edge)){
                    g.FillPath(b,outline);g.DrawPath(pen,outline);
                }
                NillyHub.AkDraw.DrawIcon(g,NillyHub.AkIcon.Search,18,19,16,Soft);
            };
            search.Click+=delegate{_txtSearch.Focus();};
            search.Resize+=delegate{search.Invalidate();};
            search.Controls.Add(_txtSearch);_searchBar.Controls.Add(search);
        }
        private void ChangeTheme(){
            if(profile!=null)profile.ChangeTheme();
            _dark=!_dark;ApplyTheme();RebuildList();
        }
        private ContextMenuStrip AccountMenu(){
            var menu=NillyHub.HubMenuColors.CreateMenu(_dark,new Font("Segoe UI",10f));
            var header=menu.Items.Add(Signed?"Nilly Graphics   ·   Συνδεδεμένος":"Nilly Graphics   ·   Επισκέπτης");
            header.ForeColor=Accent;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Signed?"Ο λογαριασμός μου":"Σύνδεση / Εγγραφή",null,delegate{BeginInvoke((Action)ManageAccount);});
            menu.Items.Add(_dark?"Φωτεινό θέμα":"Σκούρο θέμα",null,delegate{ChangeTheme();});
            foreach(ToolStripItem item in menu.Items)if(!(item is ToolStripSeparator))item.Padding=new Padding(10,9,10,9);
            return menu;
        }
        private void ShowAccountMenu(){
            if(_inModal)return;
            _inModal=true;
            var menu=AccountMenu();
            menu.Closed+=delegate{_inModal=false;if(!IsDisposed)BeginInvoke((Action)delegate{menu.Dispose();});};
            menu.Show(account,new Point(account.Width-menu.PreferredSize.Width,account.Height+4));
        }
        private void ManageAccount(){
            if(profile==null||managing||IsDisposed)return;
            managing=_inModal=true;
            bool top=TopMost;
            try{
                if(!Signed&&(_store.Vault.Count+_store.History.Count+_store.Pinned.Count>0) &&
                    MessageBox.Show(this,"Με τη σύνδεση θα κλείσει η προσωρινή συνεδρία. Το ιστορικό, τα καρφιτσωμένα και η κλειδοθήκη επισκέπτη θα χαθούν. Συνέχεια;","NillyClip Pro",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                TopMost=false;profile.ManageAccount(Handle);
            }finally{TopMost=top;_inModal=managing=false;}
            if(profile.ReloadProfile || profile.Expired)Restart();
        }
        private void Restart(){
            if(RestartRequested)return;
            RestartRequested=true;
            _paused=true;Hide();ExitApp();
        }
        private void CheckAccount(){
            if(profile!=null && !managing && profile.Expired)Restart();
        }
        private void ExportTo(ClipEntry item,string program,bool picture){
            if(_inModal || _activeTab==2 || (profile!=null&&profile.Expired))return;
            _inModal=true;
            try{
                using(var dialog=new SaveFileDialog{
                    Title="Αποθήκευση αντιγράφου και άνοιγμα",Filter=picture?"PNG|*.png":"Text|*.txt",
                    FileName=picture?"Clipboard.png":"Clipboard.txt",RestoreDirectory=true}){
                    if(dialog.ShowDialog(this)!=DialogResult.OK||RestartRequested)return;
                    if(picture){
                        using(var image=_store.ReadImage(item.ImageFile)){
                            if(image==null)return;
                            image.Save(dialog.FileName,System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }else File.WriteAllText(dialog.FileName,item.TextValue);
                    ProcessOpen(program,dialog.FileName);
                }
            }catch{if(!IsDisposed)_lblStatus.Text="Δεν έγινε η εξαγωγή.";}
            finally{_inModal=false;}
        }
        private void ProcessOpen(string program,string file){
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(program,"\""+file+"\""){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(program)});
        }
    }
}
