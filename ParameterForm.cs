using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
namespace Genesis {
 sealed class ParameterForm : Form {
  readonly ParameterSession session;
  readonly Action<string> log;
  readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
  readonly TextBox value=new TextBox{Width=120};
  readonly Button change=new Button{Text="Appliquer",AutoSize=true,Enabled=false};
  public ParameterForm(TopSolidConnector api,Action<string> logger) {
   log=logger;session=api.OpenParameters();
   Text="Paramètres — "+session.DocumentName;Width=1050;Height=600;StartPosition=FormStartPosition.CenterParent;
   Column("Index","N°",55);Column("Name","Nom",180);Column("Value","Valeur",100);Column("Unit","Unité",110);
   grid.Columns.Add(new DataGridViewCheckBoxColumn{DataPropertyName="Modifiable",HeaderText="Modifiable",FillWeight=80});
   Column("Error","Diagnostic",180);
   var bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(8)};
   var refresh=new Button{Text="Actualiser",AutoSize=true};refresh.Click+=(s,e)=>LoadRows();
   bar.Controls.Add(refresh);bar.Controls.Add(new Label{Text="Nouvelle valeur (mm ou sans unité) :",AutoSize=true,Padding=new Padding(0,7,0,0)});bar.Controls.Add(value);bar.Controls.Add(change);
   var note=new Label{Dock=DockStyle.Bottom,Height=35,Text="Aucune sauvegarde automatique. Tester sur une copie. Les paramètres calculés et les autres unités ne sont pas modifiables ici.",Padding=new Padding(8)};
   Controls.Add(grid);Controls.Add(bar);Controls.Add(note);
   grid.SelectionChanged+=(s,e)=>{var r=Selected();change.Enabled=r!=null&&r.CanEdit&&!string.IsNullOrWhiteSpace(r.Name);value.Text=r==null?"":r.Value.ToString("G17",CultureInfo.CurrentCulture);};
   change.Click+=(s,e)=>Apply();LoadRows();
  }
  void Column(string name,string header,int weight){grid.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=name,HeaderText=header,FillWeight=weight});}
  ParameterRow Selected()=>grid.CurrentRow?.DataBoundItem as ParameterRow;
  void LoadRows(){try{var rows=session.ReadAll();grid.DataSource=rows;log(rows.Count+" paramètre(s) lus : "+session.DocumentName);}catch(Exception ex){log(ex.ToString());MessageBox.Show(this,ex.Message,"Lecture impossible");}}
  void Apply(){
   var r=Selected();if(r==null||!r.CanEdit)return;
   double n;if(!double.TryParse(value.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out n)&&!double.TryParse(value.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)){MessageBox.Show(this,"Valeur numérique invalide.");return;}
   if(MessageBox.Show(this,session.DocumentName+"\n"+r.Name+" : "+r.Value+" -> "+n+" "+r.Unit+"\nConfirmer la modification ?","Genesis",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
   try{log(session.Change(r,n));LoadRows();}catch(Exception ex){log(ex.ToString());MessageBox.Show(this,ex.Message,"Modification impossible");}
  }
  protected override void Dispose(bool disposing){if(disposing)session?.Dispose();base.Dispose(disposing);}
 }
}