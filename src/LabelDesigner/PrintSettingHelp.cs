using System.Windows.Forms;
namespace EanEtikety {
public partial class PrintPanel {
 void Explain(string text,params Control[] controls){
  string translated=Loc.T(text);
  foreach(var control in controls){
   control.AccessibleDescription=translated;
   printerTip.SetToolTip(control,translated);
  }
 }
}
}
