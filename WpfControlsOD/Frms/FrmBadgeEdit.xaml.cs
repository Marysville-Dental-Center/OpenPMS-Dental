using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FrmBadgeEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public Userod UserodCur;
		///<summary>Fills the box when a card is swiped in it.</summary>
		private readonly BadgeSwipe _badgeSwipe=new BadgeSwipe();
		///<summary>READS-SIGNALS: false for a user of the OpenPMS API, which tells nobody the number of a badge. The box is empty then, whether the user has a badge or not.</summary>
		private bool _isNumberKnown=true;

		///<summary></summary>
		public FrmBadgeEdit() {
			InitializeComponent();
			_textLimits.Set<Userod>(textBadgeID,nameof(Userod.BadgeId));
			Load+=FrmBadgeEdit_Load;
			textBadgeID.PreviewTextInput+=textBadgeID_PreviewTextInput;
		}

		private void textBadgeID_PreviewTextInput(object sender,TextCompositionEventArgs e) {
			string number=null;
			for(int i=0;i<e.Text.Length;i++) {
				number=_badgeSwipe.Add(e.Text[i]);
			}
			if(number==null) {
				return;
			}
			textBadgeID.Text=number;//in place of what was in the box
			textBadgeID.Select(number.Length,0);
			e.Handled=true;
		}

		private void FrmBadgeEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textUserName.Text=UserodCur.UserName;
			_isNumberKnown=!OpenPmsDentalBusiness.Api.Rows.ApiLeftOut.IsNotKnown(UserodCur,nameof(Userod.BadgeId));
			textBadgeID.Text=_isNumberKnown ? UserodCur.BadgeId : "";
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			string refusal=UserRules.GetRefusalOfBadge(UserodCur,textBadgeID.Text);
			if(refusal!="") {
				MsgBox.Show(refusal);
				return;
			}
			if(!_isNumberKnown && UserLogOn.GetBadgeCompared(textBadgeID.Text)==""
				&& !SecurityAreaL.Ask(Lang.g(this,"The number of a badge is not shown here, and none was entered. Take the badge away from")+" "+UserodCur.UserName+"?"))
			{
				return;
			}
			if(!SecurityAreaL.TrySave(() => Userods.UpdateBadgeId(UserodCur,textBadgeID.Text))) {//MA-ROUTE-SECURITY
				return;
			}
			UserodCur.BadgeId=textBadgeID.Text;
			if(!OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOn()) {//else the API's line
				SecurityLogs.MakeLogEntry(EnumPermType.BadgeIdEdit,0,"The BadgeId for "+UserodCur.UserName+" was edited.");
			}
			IsDialogOK=true;
			DataValid.SetInvalid(InvalidType.Security);
		}

	}
}