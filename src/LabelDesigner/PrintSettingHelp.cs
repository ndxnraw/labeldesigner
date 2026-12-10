using System.Windows.Forms;
namespace EanEtikety {
public partial class PrintPanel {
 static Label Explain(TableLayoutPanel fields,string text,params Control[] controls){
  string translated=Loc.T(text);foreach(var control in controls)control.AccessibleDescription=translated;
  var caption=new Label{Text=translated,AutoSize=true,UseMnemonic=false,AccessibleName=Loc.T("Vysvetlenie nastavenia")};
  Add(fields,caption);
  return caption;
 }
}
}
