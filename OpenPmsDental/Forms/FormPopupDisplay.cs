using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary>This control should not be resized, except by the user. Dentists can enter sensitive information in the area below what is normally shown.</summary>
	public partial class FormPopupDisplay:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Popup PopupCur;

		///<summary>Will be zero unless user successfully clicked a disable time interval.  Accepted range is 1 to 1440 (24hrs)</summary>
		public int MinutesDisabled;

		///<summary></summary>
		public FormPopupDisplay() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Popup>(textDescription,nameof(Popup.Description));
			Lan.F(this);
		}

		private void FormPopupDisplay_Load(object sender,EventArgs e) {
			//This homogenizes the display because sometimes popups are stored with "\n" and sometimes they are saved with "\r\n"
			textDescription.Text=PopupCur.Description.Replace("\r\n","\n").Replace("\n","\r\n");
			if(PopupCur.UserNum!=0) {
				//Display last user to edit PopupCur, or "Unknown(5)" if user not found.
				textUser.Text=Userods.GetUser(PopupCur.UserNum)?.UserName??(Lan.g(this,"Unknown")+$"({POut.Long(PopupCur.UserNum)})");
			}
			textCreateDate.Text="";
			if(PopupCur.DateTimeEntry.Year>1880) {
				textCreateDate.Text=PopupCur.DateTimeEntry.ToShortDateString()+" "+PopupCur.DateTimeEntry.ToShortTimeString();
			}
			textEditDate.Text="";
			ShowLastEdit();
			for(int i=1;i<=4;i++) {
				comboMinutes.Items.Add(i.ToString());
			}
			for(int i=1;i<=11;i++) {
				comboMinutes.Items.Add((i*5).ToString());
			}
			comboMinutes.Text="10";
			for(int i=1;i<=12;i++) {
				comboHours.Items.Add(i.ToString());
			}
			comboHours.Text="1";
			MinutesDisabled=0;
			if(PopupCur.UserNum==Security.CurUser.UserNum
				|| Security.IsAuthorized(EnumPermType.PopupEdit,true)) {
				return;
			}
			textDescription.ReadOnly=true;
		}

		///<summary>The entry date of the last change that was archived for this popup. Through the OpenPMS API it is filled in as soon as it is there; without an answer it stays blank.</summary>
		private async void ShowLastEdit() {
			try {
				long popupNum=PopupCur.PopupNum;
				DateTime dateT=OpenPmsDentalBusiness.Api.PatientsArea.FamilyPopupList.IsOn ? await System.Threading.Tasks.Task.Run(() => Popups.GetLastEditDateTimeForPopup(popupNum)) : Popups.GetLastEditDateTimeForPopup(popupNum);
				if(dateT.Year > 1880 && !IsDisposed) {
					textEditDate.Text=dateT.ToShortDateString()+" "+dateT.ToShortTimeString();
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Popup: when it was changed last was not read: "+ex.ToLogLine());
			}
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(PopupCur.Description.Replace("\r","")!=textDescription.Text.Replace("\r","")) {//if user changed the note. remove "\r" to homogenize line returns because "\r\n" is the same as "\n"
				if(MsgBox.Show(this,MsgBoxButtons.OKCancel,"Save changes to note?")) {
					Popup popupOld=PopupCur.Copy();
					PopupCur.Description=textDescription.Text;
					if(!SetupListsL.TrySave(() => Popups.SaveChanges(PopupCur,popupOld,isFromDisplay:true),PopupCur,popupOld)) {
						return;
					}
				}
			}
			else {
				MinutesDisabled=10;
			}
			DialogResult=DialogResult.OK;
		}

	}
}