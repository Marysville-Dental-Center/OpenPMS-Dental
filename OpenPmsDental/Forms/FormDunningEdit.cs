using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormDunningEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private Dunning _dunning;
		///<summary>As the window read it, for its save.</summary>
		private Dunning _dunningOld;

		///<summary></summary>
		public FormDunningEdit(Dunning dunning)
		{
			//
			// Required for Windows Form Designer support
			//
			_dunning=dunning.Copy();
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Dunning>(textDunMessage,nameof(Dunning.DunMessage));
			_textLimits.Set<Dunning>(textMessageBold,nameof(Dunning.MessageBold));
			_textLimits.Set<Dunning>(textEmailBody,nameof(Dunning.EmailBody));
			_textLimits.Set<Dunning>(textEmailSubject,nameof(Dunning.EmailSubject));
			Lan.F(this);
		}

		private void FormDunningEdit_Load(object sender, System.EventArgs e) {
			_dunningOld=_dunning.Copy();
			if(PrefC.HasClinicsEnabled) {
				if(_dunning.ClinicNum==-2) {
					comboClinics.IsAllSelected=true;
				}
				else {
					comboClinics.SelectClinicOfRow(_dunning.ClinicNum,IsNew);
				}
			}
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				checkSuperFamily.Visible=true;
				checkSuperFamily.Checked=_dunning.IsSuperFamily;
			}
			listBillType.Items.Add(Lan.g(this,"all"),new Def());
			listBillType.Items.AddList(Defs.GetDefsForCategory(DefCat.BillingTypes,true),x => x.ItemName);
			listBillType.SetSelectedDefNum(DefCat.BillingTypes,_dunning.BillingType);
			switch(_dunning.AgeAccount){
				case 0:
					radioAny.Checked=true;
					break;
				case 30:
					radio30.Checked=true;
					break;
				case 60:
					radio60.Checked=true;
					break;
				case 90:
					radio90.Checked=true;
					break;
			}
			switch(_dunning.InsIsPending){
				case YN.Unknown:
					radioU.Checked=true;
					break;
				case YN.Yes:
					radioY.Checked=true;
					break;
				case YN.No:
					radioN.Checked=true;
					break;
			}
			textDaysInAdvance.Text=_dunning.DaysInAdvance.ToString();
			textDunMessage.Text=_dunning.DunMessage;
			textMessageBold.Text=_dunning.MessageBold;
			textEmailBody.Text=_dunning.EmailBody;
			textEmailSubject.Text=_dunning.EmailSubject;
			FillEmailType();
		}

		///<summary>Since Open Dental 26.1 the e-mail override can be plain text, HTML inside the e-mail master template, or raw HTML.</summary>
		private void FillEmailType() {
			comboEmailType.Items.Add(Lan.g(this,"Plain Text"),EmailType.Regular);
			comboEmailType.Items.Add(Lan.g(this,"HTML"),EmailType.Html);
			comboEmailType.Items.Add(Lan.g(this,"Raw HTML"),EmailType.RawHtml);
			comboEmailType.SetSelectedEnum(BillingEmailHtml.ToEmailType((int)_dunning.EmailType));
		}

		///<summary>Opens the HTML editor and preview that e-mail templates use. Saving there makes the override HTML, or raw HTML when that box is
		///checked.</summary>
		private void butEditHtml_Click(object sender,EventArgs e) {
			using FormEmailEdit formEmailEdit=new FormEmailEdit();
			formEmailEdit.MarkupText=textEmailBody.Text;
			formEmailEdit.IsRaw=comboEmailType.GetSelected<EmailType>()==EmailType.RawHtml;
			formEmailEdit.ShowDialog();
			if(formEmailEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			textEmailBody.Text=formEmailEdit.MarkupText;
			if(formEmailEdit.IsRaw) {
				comboEmailType.SetSelectedEnum(EmailType.RawHtml);
			}
			else {
				comboEmailType.SetSelectedEnum(EmailType.Html);
			}
		}

		private void radioAny_CheckedChanged(object sender,EventArgs e) {
				labelDaysInAdvance.Visible=!radioAny.Checked;
				textDaysInAdvance.Visible=!radioAny.Checked;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
			}
			else{
				try {
					Dunnings.Delete(_dunning);
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {//SP-STMT: the OpenPMS API refused it.
					MessageBox.Show(this,ex.Message);
					return;
				}
				DialogResult=DialogResult.OK;
			}
		}

		///<summary>What somebody else stored meanwhile, for the numbers that have a name in this window.</summary>
		private static string GetTextOfStored(string name,System.Text.Json.Nodes.JsonNode value) {
			return name switch {
				nameof(Dunning.BillingType) => (long)value==0 ? Lan.g("FormDunningEdit","all") : Defs.GetName(DefCat.BillingTypes,(long)value),
				nameof(Dunning.AgeAccount) => ((int)value).ToString(),
				nameof(Dunning.DaysInAdvance) => ((int)value).ToString(),
				nameof(Dunning.ClinicNum) => (long)value==-2 ? Lan.g("FormDunningEdit","All") : Clinics.GetAbbr((long)value),
				_ => null,
			};
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDaysInAdvance.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDunMessage.Text=="" 
				&& textMessageBold.Text==""
				&& textEmailSubject.Text=="" 
				&& textEmailBody.Text=="") 
			{
				MsgBox.Show(this,"All messages cannot be blank.");
				return;
			}
			string emailBodyError=BillingEmailHtml.GetBodyError(textEmailBody.Text,comboEmailType.GetSelected<EmailType>());
			if(emailBodyError!="") {
				MessageBox.Show(Lan.g(this,"The email body is not valid HTML. Fix it with Edit HTML, or choose Plain Text.")+"\r\n"+emailBodyError);
				return;
			}
			_dunning.BillingType=listBillType.GetSelectedDefNum();//0 is all
			_dunning.AgeAccount=(byte)(30*new List<RadioButton> { radioAny,radio30,radio60,radio90 }.FindIndex(x => x.Checked));//0, 30, 60, or 90
			_dunning.InsIsPending=(YN)new List<RadioButton> { radioU,radioY,radioN }.FindIndex(x => x.Checked);//0=Unknown, 1=Yes, 2=No
			_dunning.DaysInAdvance=0;//default will be 0
			if(!radioAny.Checked) {
				_dunning.DaysInAdvance=PIn.Int(textDaysInAdvance.Text);//blank=0
			}
			_dunning.DunMessage=textDunMessage.Text;
			_dunning.MessageBold=textMessageBold.Text;
			_dunning.EmailBody=textEmailBody.Text;
			_dunning.EmailSubject=textEmailSubject.Text;
			_dunning.EmailType=comboEmailType.GetSelected<EmailType>();
			_dunning.IsSuperFamily=checkSuperFamily.Checked;
			if(PrefC.HasClinicsEnabled) {
				_dunning.ClinicNum=comboClinics.GetClinicNumToStore(_dunning.ClinicNum);
			}
			//SP-STMT: refused by the OpenPMS API, _dunning is again what the list behind this window shows.
			if(!SetupListsL.TrySave(() => {
				if(IsNew){
					Dunnings.Insert(_dunning);
					return;
				}
				ChangedElsewhereL.Save(this,() => Dunnings.Update(_dunning,_dunningOld),GetTextOfStored);
			},_dunning,_dunningOld)) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}