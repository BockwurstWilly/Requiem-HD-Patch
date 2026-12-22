using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using static RequiemHD.Brass;
using static RequiemHD.Theme;

namespace RequiemHD {
sealed class ReportForm : Form {
    static string L(string de,string en){return T.German?de:en;}
    static Rectangle R(int x,int y,int w,int h){return new Rectangle(Px(x),Px(y),Px(w),Px(h));}
    bool expanded;
    public ReportForm(string report,string path,string recipient){
        Text="Requiem HD | "+L("Absturzbericht","Crash report");
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=CreateGraphics())Theme.Init(Math.Min(g.DpiX/96f,Math.Min((area.Width-12)/560f,(area.Height-12)/512f)));
        BackColor=Theme.Panel;ForeColor=Theme.Text;Font=Body;
        DoubleBuffered=true;
        var question=Theme.Label(L("Fehlerbericht senden?","Send error report?"),new Font("Georgia",21*Zoom,FontStyle.Bold,GraphicsUnit.Pixel),AccentLight);
        question.AutoSize=false;question.TextAlign=ContentAlignment.MiddleCenter;
        question.Bounds=R(18,63,524,34);
        var note=Theme.Label(L("Ja öffnet eine E-Mail an ","Yes opens an email to ")+recipient,Field,Theme.Text);
        if(Diagnosis.Mail(report).Length>1900)note.Text=L("Erst kopieren, dann mit Ja den E-Mail-Entwurf öffnen.","Copy first, then choose Yes to open an email draft.");
        note.AutoSize=false;note.TextAlign=ContentAlignment.MiddleCenter;
        note.Bounds=R(12,99,536,26);
        var box=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,
            BorderStyle=BorderStyle.None,ForeColor=Theme.Text,BackColor=Back,
            Font=new Font("Consolas",14*Zoom,FontStyle.Regular,GraphicsUnit.Pixel),
            Text=report,Bounds=R(30,232,500,224),AccessibleName=Text};
        var file=new TextBox{ReadOnly=true,BorderStyle=BorderStyle.None,Font=Small,BackColor=Theme.Panel,
            ForeColor=TextDim,Text=path,Bounds=R(23,475,514,22),AccessibleName=L("Datei","File")};
        var details=new BrassButton("Details",BrassButton.Kind.Link);
        var copy=new BrassButton(L("Kopieren","Copy"),BrassButton.Kind.Link);
        var yes=Theme.Button(L("Ja","Yes"),true);
        var no=Theme.Button(L("Nein","No"));
        yes.Bounds=R(151,141,122,42);no.Bounds=R(287,141,122,42);
        details.Bounds=R(169,185,104,30);copy.Bounds=R(287,185,104,30);
        no.DialogResult=DialogResult.Cancel;
        Controls.AddRange(new Control[]{question,note,yes,no,details,copy,box,file});
        Action<bool> resize=open=>{
            expanded=open;
            box.Visible=file.Visible=open;
            details.Text=open?L("Ausblenden","Hide"):"Details";
            ClientSize=new Size(Px(560),Px(open?512:226));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            Invalidate(true);
        };
        resize(false);
        details.Click+=(o,e)=>resize(!expanded);
        copy.Click+=(o,e)=>{try{Clipboard.SetText(report);copy.Text=L("Kopiert","Copied");}catch{resize(true);box.Focus();box.SelectAll();}};
        yes.Click+=(o,e)=>{
            try{
                var uri=Diagnosis.Mail(report);
                if(uri.Length>1900){
                    uri=uri.Substring(0,uri.IndexOf("&body=",StringComparison.Ordinal));
                    note.Text=L("Langer Bericht: Kopieren und in die E-Mail einfügen.","Long report: copy and paste into the draft.");
                    copy.Focus();
                }
                Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
            }catch{
                note.Text=L("Bericht kopieren und mailen an ","Copy the report and email it to ")+recipient;
                copy.Focus();
            }
        };
        CancelButton=no; ActiveControl=no;
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x84 && (int)m.Result==1 && PointToClient(Cursor.Position).Y<Px(56))m.Result=(IntPtr)2;
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;var state=g.Save();
        g.ScaleTransform(Zoom,Zoom);
        int h=expanded?512:226;
        g.Clear(Theme.Panel);
        Fade(g,0x514433,0x1e1711,6,6,548,44);
        Rim(g,0xc3a372,0x675238,0,0,560,h);
        Rim(g,0x856844,0x51442f,5,5,550,h-10);
        if(expanded){
            Rim(g,0x896a45,0x4c3a27,21,223,518,242);
            Fill(g,0x14100e,22,224,516,240);
        }
        Icon(g,0xff,30,28,0xe5c28a);
        Title(g,"REQUIEM HD",102,28,13,1,0xe5c28a);
        Title(g,L("ABSTURZBERICHT","CRASH REPORT"),287,28,16,1,0xf3cd98);
        Title(g,RequiemHD.Version.Text,478,28,13,1,0xe5c28a,false);
        Line(g,0x81633d,6,50,553,50);
        g.Restore(state);
    }
}
}
