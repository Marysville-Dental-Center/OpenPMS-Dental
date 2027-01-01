using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;
using OpenPmsDental.Bridges;
using OpenPmsDentalBusiness.VendorDirect;
using EdgeExpressProps = OpenPmsDentalBusiness.ProgramProperties.PropertyDescs.EdgeExpress;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormClaimPayEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public ClaimPayment ClaimPaymentCur;
		///<summary>List of defs of type ClaimPaymentGroup</summary>
		private List<Def> _listDefsClaimPaymentGroups;
		///<summary>Used to tell if a InsPayCreate log is necessary instead of a InsPayEdit log when IsNew is set to false.</summary>
		public bool IsCreateLogEntry;
		///<summary>This is the deposit that was originally associated to the claimpayment OR is set to a deposit that came back from the Deposit Edit window via the Edit button.
		///Can be null if no deposit was associated to the claimpayment passed in or if the user deletes the deposit via the Edit window.</summary>
		private Deposit _depositOld;
		///<summary>Set to the value of PrefName.ShowAutoDeposit on load.</summary>
		private bool _hasAutoDeposit;
		///<summary>Gets set to true when the user deletes the Deposit from the Edit Deposit window.</summary>
		private bool _isAutoDepositDeleted;
		///<summary>The automatic deposit that this window has just stored, until the insurance payment is stored on it. 0 without one.</summary>
		private long _depositNumInserted;
		///<summary>The amount that the deposit's amount was last filled with; the deposit follows only an amount that staff changed.</summary>
		private double _amountOfDeposit;
		private ErrorProvider _errorProvider=new ErrorProvider();
		private bool _isMissingRequiredFields;
		private bool _isValidating=false;
		private List<RequiredField> _listRequiredFields;
		private ClaimPayment _claimPaymentOld;
		///<summary>A new payment that was sent to the OpenPMS API without an answer: it may be saved, though this window was closed without it.</summary>
		public bool IsMaybeSaved { get; private set; }
		///<summary>Save was refused since the payment was changed after this window read it, or after an earlier try of this save: whoever opened the window reads it again.</summary>
		public bool IsChangedElsewhere { get; private set; }
		/// <summary>Set to true to not check Insurance Payment Edit permission when finalizing a payment.</summary>
		public bool IsFinalizePayment;

		///<summary></summary>
		public FormClaimPayEdit(ClaimPayment claimPaymentCur) {
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<Deposit>(textBoxBatchNum,nameof(Deposit.Batch));
			_textLimits.Set<ClaimPayment>(textCheckNum,nameof(ClaimPayment.CheckNum));
			_textLimits.Set<ClaimPayment>(textBankBranch,nameof(ClaimPayment.BankBranch));
			_textLimits.Set<ClaimPayment>(textCarrierName,nameof(ClaimPayment.CarrierName));
			_textLimits.Set<ClaimPayment>(textNote,nameof(ClaimPayment.Note));
			ClaimPaymentCur=claimPaymentCur;
			if(!InsurancePaymentReads.IsOn()) {//else in Load
				_depositOld=Deposits.GetOne(claimPaymentCur.DepositNum);
			}
			_claimPaymentOld=claimPaymentCur.Copy();
			Lan.F(this);
		}

		private void FormClaimPayEdit_Load(object sender, System.EventArgs e) {
			if(!Reads_Load()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(IsNew) {//security for new and finalized claim payments already checked before this form opens
				textAmount.Select();
			} 
			else {
				textCheckNum.Select();//If new, then the amount would have been selected.
				if(!IsFinalizePayment && !Security.IsAuthorized(EnumPermType.InsPayEdit,ClaimPaymentCur.CheckDate)){
					butSave.Enabled=false;
				}
			}
			if(PrefC.HasClinicsEnabled) {
				comboClinic.SelectClinicOfRow(ClaimPaymentCur.ClinicNum,IsNew);
			}
			else {
				labelClinic.Visible=false;
			}
			List<Def> listDefsInsurancePaymentTypes=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,isShort:true);
			comboPayType.Items.AddDefs(listDefsInsurancePaymentTypes);
			comboPayType.SetSelectedDefNum(ClaimPaymentCur.PayType);
			//Select the 'default' or first payment type when there are InsurancePaymentTypes and none are selected.
			if(listDefsInsurancePaymentTypes.Count > 0 
				&& ClaimPaymentCur.PayType==0
				&& !PrefC.GetBool(PrefName.ClaimPaymentPickStatementType)) 
			{
				comboPayType.SetSelectedDefNum(listDefsInsurancePaymentTypes.First().DefNum);
			}
			if(ClaimPaymentCur.CheckDate.Year>1880) {
				textDate.Text=ClaimPaymentCur.CheckDate.ToShortDateString();
			}
			if(ClaimPaymentCur.DateIssued.Year>1880) {
				textDateIssued.Text=ClaimPaymentCur.DateIssued.ToShortDateString();
			}
			_listRequiredFields=RequiredFields.GetWhere(x => x.FieldType==RequiredFieldType.InsPayEdit);
			SetRequiredFields();
			_errorProvider.BlinkStyle=ErrorBlinkStyle.NeverBlink;
			textCheckNum.Text=ClaimPaymentCur.CheckNum;
			textBankBranch.Text=ClaimPaymentCur.BankBranch;
			textAmount.Text=ClaimPaymentCur.CheckAmt.ToStringNetFx("F");
			_amountOfDeposit=ClaimPaymentCur.CheckAmt;
			textCarrierName.Text=ClaimPaymentCur.CarrierName;
			textNote.Text=ClaimPaymentCur.Note;
			_listDefsClaimPaymentGroups=Defs.GetDefsForCategory(DefCat.ClaimPaymentGroups,isShort:true);
			FillComboPaymentGroup(ClaimPaymentCur.PayGroup);
			CheckUIState();
			_hasAutoDeposit=PrefC.GetBool(PrefName.ShowAutoDeposit);
			FillAutoDepositDetails();
			Plugins.HookAddCode(this,"FormClaimPayEdit.Load_end",ClaimPaymentCur);
		}

		///<summary>Fills auto deposit group box for the attached deposit. Also handles the logic of hiding itself depending on the preference 'ShowAutoDeposit'.</summary>
		private void FillAutoDepositDetails() {
			//Do not show the Auto Deposit Details when users have the preference turned off and there is no deposit currently attached.
			if(_isAutoDepositDeleted || (!_hasAutoDeposit && _depositOld==null)) {
				groupBoxDeposit.Visible=false;
				return;
			}
			//Alter the text on the group box if the deposit associated to this claim payment was an auto deposit.
			groupBoxDeposit.Text=Lan.g(this,"Auto Deposit Details");
			if(_depositOld!=null && _depositOld.DepositAccountNum==0) {
				groupBoxDeposit.Text=Lan.g(this,"Deposit Details");
			}
			//Fill deposit account num drop down
			comboDepositAccountNum.Items.Clear();
			comboDepositAccountNum.Items.AddDefs(Defs.GetDefsForCategory(DefCat.AutoDeposit,isShort:true));
			//Auto deposit pref enabled and the Claim Payment IsNew or had its Auto Deposit deleted.
			if(_hasAutoDeposit && _depositOld==null) {
				//Prefill some fields within the auto deposit details from the insurance payment fields to be nice.
				if(string.IsNullOrWhiteSpace(validDepositDate.Text)) {
					validDepositDate.Text=DateTime.Now.ToShortDateString();
				}
				if(string.IsNullOrWhiteSpace(validDoubleDepositAmt.Text)) {
					validDoubleDepositAmt.Text=textAmount.Text;
				}
			}
			if(_depositOld!=null) {//check for an existing deposit
				//Disable all controls within the Auto Deposit Details group box except the Edit button.
				//Per Mark we don't want users to edit directly in this form, but rather open FormDepositEdit.
				for(int i=0;i<this.groupBoxDeposit.Controls.Count;i++) {
					if(this.groupBoxDeposit.Controls[i]==butDepositEdit) {
						continue;
					}
					ODException.SwallowAnyException(() => { this.groupBoxDeposit.Controls[i].Enabled=(_depositOld==null); });
				}
			}
			//Any values within _depositOld should ALWAYS override claim payment values mainly because the user could have changed depositOld via the Edit button.
			if(_depositOld!=null) {
				butDepositEdit.Visible=true;
				validDepositDate.Text=_depositOld.DateDeposit.ToShortDateString();
				validDoubleDepositAmt.Text=_depositOld.Amount.ToStringNetFx();
				textBoxBatchNum.Text=_depositOld.Batch;
				comboDepositAccountNum.SetSelectedDefNum(_depositOld.DepositAccountNum);
			}
		}

		///<summary>Returns a new deposit object from the UI values on the form.
		///Any values that do not have a UI in this window will be inherited from _depositOld if it is not null.</summary>
		private Deposit GetDepositCur() {
			Deposit depositCur=new Deposit();
			if(_depositOld!=null) {//Maintain the values of the existing deposit if it exists
				depositCur=_depositOld.Copy();
			}
			//Update UI values
			depositCur.Amount=PIn.Double(validDoubleDepositAmt.Text);
			depositCur.DateDeposit=PIn.Date(validDepositDate.Text);
			depositCur.Batch=PIn.String(textBoxBatchNum.Text);
			depositCur.DepositAccountNum=comboDepositAccountNum.GetSelectedDefNum();
			return depositCur;
		}

		///<summary>Mimics FormPayment.CheckUIState(). A card processor's button shows only when its program link is enabled and set up for the selected
		///clinic (PaymentWindowRules), and the processor allows new cards; there is no fallback that shows processors that aren't set up.</summary>
		private void CheckUIState() {
			Program progXcharge=Programs.GetCur(ProgramName.Xcharge);
			Program progPayConnect=Programs.GetCur(ProgramName.PayConnect);
			Program progPaySimple=Programs.GetCur(ProgramName.PaySimple);
			Program progEdgeExpress=Programs.GetCur(ProgramName.EdgeExpress);
			panelXcharge.Visible=false;
			butPayConnect.Visible=false;
			butPaySimple.Visible=false;
			panelEdgeExpress.Visible=false;
			long clinicNum=GetClinicNumSelected();
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.PaymentTypes,isShort:true);
			//Users can have mutiple CC processing programs, so we will show every program they have enabled and set up.
			if(progPayConnect!=null
				&& !PIn.Bool(ProgramProperties.GetPropVal(progPayConnect.ProgramNum,PayConnect.ProgramProperties.PayConnectPreventSavingNewCC,clinicNum)))
			{
				butPayConnect.Visible=PaymentWindowRules.ShowPayConnect(clinicNum,listDefs);
			}
			if(progXcharge!=null && progXcharge.Enabled
				&& !PIn.Bool(ProgramProperties.GetPropVal(progXcharge.ProgramNum,ProgramProperties.PropertyDescs.XCharge.XChargePreventSavingNewCC,clinicNum)))
			{
				if(PrefC.HasClinicsEnabled) {//if clinics are enabled, X-Charge is enabled if the PaymentType is valid and the Username and Password are not blank
					string paymentType=ProgramProperties.GetPropVal(progXcharge.ProgramNum,"PaymentType",clinicNum);
					if(!string.IsNullOrEmpty(ProgramProperties.GetPropVal(progXcharge.ProgramNum,"Username",clinicNum))
						&& ProgramProperties.IsEntered(progXcharge.ProgramNum,"Password",clinicNum)
						&& listDefs.Any(x => x.DefNum.ToString()==paymentType))
					{
						panelXcharge.Visible=true;
					}
				}
				else {//if clinics are disabled, X-Charge button will be visible if X-Charge has been enabled in program links
					panelXcharge.Visible=true;
				}
			}
			if(progPaySimple!=null
				&& !PIn.Bool(ProgramProperties.GetPropVal(progPaySimple.ProgramNum,PaySimple.PropertyDescs.PaySimplePreventSavingNewCC,clinicNum)))
			{
				butPaySimple.Visible=PaymentWindowRules.ShowPaySimple(clinicNum,listDefs);
			}
			if(progEdgeExpress!=null
				&& !PIn.Bool(ProgramProperties.GetPropVal(progEdgeExpress.ProgramNum,EdgeExpressProps.PreventSavingNewCC,clinicNum)))
			{
				panelEdgeExpress.Visible=PaymentWindowRules.ShowEdgeExpress(clinicNum);
			}
			groupPrepaid.Visible=(panelXcharge.Visible || butPayConnect.Visible || butPaySimple.Visible || panelEdgeExpress.Visible);
		}

		private long GetClinicNumSelected() {
			if(!PrefC.HasClinicsEnabled) {
				return 0;
			}
			return comboClinic.GetClinicNumToStore(0);
		}

		private void butCarrierSelect_Click(object sender,EventArgs e) {
			CheckUIState();
			using FormCarriers formCarriers=new FormCarriers();
			formCarriers.IsSelectMode=true;
			formCarriers.ShowDialog();
			if(formCarriers.DialogResult==DialogResult.OK) {
				textCarrierName.Text=formCarriers.CarrierSelected.CarrierName;
			}
		}

		private void FillComboPaymentGroup(long selectedDefNum=0) {
			comboPayGroup.Items.Clear();
			//If there are no claim payment group defs, hide the options per Nathan's request.
			if(_listDefsClaimPaymentGroups.Count==0) {
				comboPayGroup.Visible=false;
				butPickPaymentGroup.Visible=false;
				labelClaimPaymentGroup.Visible=false;
				return;
			}
			for(int i = 0;i<_listDefsClaimPaymentGroups.Count;i++) {
				Def def=_listDefsClaimPaymentGroups[i];
				comboPayGroup.Items.Add(def.ItemName);
				if(selectedDefNum==def.DefNum) {
					comboPayGroup.SelectedIndex=i;
				}
			}
			if(selectedDefNum==0) {
				comboPayGroup.SelectedIndex=0; //there should always be one selected.
			}
		}

		///<summary>Used to keep the Claim Payment amount and Auto Deposit amount in sync. They should always match when creating a new Claim Payment. Only an amount that staff changed is copied, and never to a
		///deposit slip with other payments.</summary>
		private void TextAmount_Leave(object sender,EventArgs e) {
			if(!textAmount.IsValid()) {
				return;//Save says so. In the deposit's box, which staff can't type in, it would stay after the amount was corrected, and Save would refuse the payment for good.
			}
			double amount=PIn.Double(textAmount.Text);
			if(CompareDouble.IsEqual(amount,_amountOfDeposit)) {
				return;
			}
			if(_depositOld!=null && _depositOld.DepositNum!=_depositNumInserted && !HasAutoDeposit()) {
				return;
			}
			_amountOfDeposit=amount;
			validDoubleDepositAmt.Text=textAmount.Text;
		}

		private void butDepositEdit_Click(object sender,EventArgs e) {
			//The user may have edited fields before hitting the "Edit" button.
			Deposit deposit=GetDepositCur();
			if(InsurancePaymentReads.IsOn() && !DepositReads.IsOn()) {//what is read with the payment is not all of the deposit
				deposit=Deposits.GetOne(ClaimPaymentCur.DepositNum)??deposit;
			}
			using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit);
			formDepositEdit.ShowDialog();
			if(formDepositEdit.DialogResult==DialogResult.OK) {//Made changes, update deposit values
				//Get the deposit associated to our claimpayment and update this form with it.
				if(!TryReadDeposit()) {
					return;
				}
				//User deleted the deposit so dissaociate it from the claim payment.
				if(_depositOld==null) {
					ClaimPaymentCur.DepositNum=0;
					_isAutoDepositDeleted=true;
				}
				FillAutoDepositDetails();
			}
		}

		private void butPickPaymentGroup_Click(object sender,EventArgs e) {
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ClaimPaymentGroups);
			formDefinitionPicker.ShowDialog();
			if(formDefinitionPicker.DialogResult==DialogResult.OK && !formDefinitionPicker.ListDefsSelected.IsNullOrEmpty()) {
				FillComboPaymentGroup(formDefinitionPicker.ListDefsSelected[0].DefNum);
			}
		}

		///<summary>Before an insurer's card is run: false, with the message Save would show, when the insurance payment could not be saved with its date (ANS-LEDGER: a card is never charged
		///first and refused afterwards).</summary>
		private bool IsCardAllowed() {
			if(!textAmount.IsValid()) {
				MsgBox.Show(this,"Please enter a valid amount.");
				textAmount.Focus();
				return false;
			}
			if(textDate.Text=="" || !textDate.IsValid()) {
				MsgBox.Show(this,"Please enter a date.");
				return false;
			}
			DateTime dateCheck=PIn.Date(textDate.Text);
			if(!PrefC.GetBool(PrefName.AllowFutureInsPayments) && dateCheck.Date>DateTime.Today) {
				MsgBox.Show(this,"Insurance Payment Date must not be a future date.");
				return false;
			}
			return Security.IsAuthorized(IsNew || IsFinalizePayment ? EnumPermType.InsPayCreate : EnumPermType.InsPayEdit,dateCheck);
		}

		///<summary>MA-ROUTE-LEDGER: who pays by card, and for which day.</summary>
		private void SetInsurersCard(FormPayment formPayment) {
			formPayment.CarrierNameOfCard=textCarrierName.Text;
			formPayment.DatePayOfCard=PIn.Date(textDate.Text);
		}

		///<summary>The contents of this event mimic FormPayment.panelXcharge_MouseClick().</summary>
		private void panelXcharge_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button != MouseButtons.Left) {
				return;
			}
			if(textAmount.Text=="" || PIn.Double(textAmount.Text)==0) {
				MsgBox.Show(this,"Please enter an amount first.");
				textAmount.Focus();
				return;
			}
			if(!IsCardAllowed()) {
				return;
			}
			Payment payment=new Payment();
			payment.ClinicNum=GetClinicNumSelected();
			FormPayment formPayment=new FormPayment(new Patient(),new Family(),payment,false);
			SetInsurersCard(formPayment);
			string tranDetail=null;
			try {
				tranDetail=formPayment.MakeXChargeTransaction(PIn.Double(textAmount.Text));
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"Error processing transaction.\r\n\r\nPlease contact support with the details of this error:")
					//The rest of the message is not translated on purpose because we here at HQ need to always be able to quickly read this part.
					+"\r\nLast valid milestone reached: "+formPayment.XchargeMilestone,ex);
			}
			if(tranDetail!=null) {
				if(textNote.Text!="") {
					textNote.Text+="\r\n";
				}
				textNote.Text+=tranDetail;
				ClaimPaymentCur.ProcessorNote+=tranDetail+"\n";//its numbers stay in the note (CardNote.WithoutCardNumbers)
			}
		}

		private void butPayConnect_Click(object sender,EventArgs e) {
			if(textAmount.Text=="" || PIn.Double(textAmount.Text)==0) {
				MsgBox.Show(this,"Please enter an amount first.");
				textAmount.Focus();
				return;
			}
			if(!IsCardAllowed()) {
				return;
			}
			Payment payment=new Payment();
			payment.ClinicNum=GetClinicNumSelected();
			Patient patient=new Patient();
			Family family=new Family();
			using FormPayment formPayment=new FormPayment(patient,family,payment,doPreferCurrentPat:false);
			SetInsurersCard(formPayment);
			string tranDetail=formPayment.MakePayConnectTransaction(PIn.Double(textAmount.Text));
			if(tranDetail!=null) {
				if(textNote.Text!="") {
					textNote.Text+="\r\n";
				}
				textNote.Text+=tranDetail;
				ClaimPaymentCur.ProcessorNote+=tranDetail+"\n";//its numbers stay in the note (CardNote.WithoutCardNumbers)
			}
		}

		private void butPaySimple_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			if(textAmount.Text=="" || PIn.Double(textAmount.Text)==0) {
				MsgBox.Show(this,"Please enter an amount first.");
				textAmount.Focus();
				return;
			}
			if(!IsCardAllowed()) {
				return;
			}
			Payment payment=new Payment();
			payment.ClinicNum=GetClinicNumSelected();
			Patient patient=new Patient();
			Family family=new Family();
			using FormPayment formPayment=new FormPayment(patient,family,payment,doPreferCurrentPat:false);
			SetInsurersCard(formPayment);
			string tranDetail=formPayment.MakePaySimpleTransaction(PIn.Double(textAmount.Text),textCarrierName.Text);
			if(tranDetail!=null) {
				if(textNote.Text!="") {
					textNote.Text+="\r\n";
				}
				textNote.Text+=tranDetail;
				ClaimPaymentCur.ProcessorNote+=tranDetail+"\n";//its numbers stay in the note (CardNote.WithoutCardNumbers)
			}
		}

		private void panelEdgeExpress_MouseClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			if(textAmount.Text=="" || PIn.Double(textAmount.Text)==0) {
				MsgBox.Show(this,"Please enter an amount first.");
				textAmount.Focus();
				return;
			}
			if(!IsCardAllowed()) {
				return;
			}
			Payment payment=new Payment();
			payment.ClinicNum=GetClinicNumSelected();
			Patient patient=new Patient();
			Family family=new Family();
			using FormPayment formPayment=new FormPayment(patient,family,payment,doPreferCurrentPat:false);
			SetInsurersCard(formPayment);
			string tranDetail=null;
			try {
				tranDetail=formPayment.MakeEdgeExpressTransaction(PIn.Double(textAmount.Text));
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"Error processing transaction.\r\n\r\nPlease contact support with the details of this error:")+"\r\n"+ex.Message,ex);
			}
			if(tranDetail!=null) {
				if(textNote.Text!="") {
					textNote.Text+="\r\n";
				}
				textNote.Text+=tranDetail;
				ClaimPaymentCur.ProcessorNote+=tranDetail+"\n";//its numbers stay in the note (CardNote.WithoutCardNumbers)
			}
		}

		//<summary>Will do the following things to the UI:
		//1.  Puts an asterisk next to each label that has a required field
		//2.  Identifies all RequiredFields that do not have their condition met.</summary>
		private void SetRequiredFields() {
			_isMissingRequiredFields=false;
			bool areConditionsMet;
			for(int i=0;i<_listRequiredFields.Count;i++) {
				areConditionsMet=ConditionsAreMet(_listRequiredFields[i]);
				if(areConditionsMet) {
					labelRequiredFields.Visible=true;
				}
				switch(_listRequiredFields[i].FieldName) {
					case RequiredFieldName.InsPayEditClinic:
						SetRequiredComboBoxClinicPicker(labelClinic,comboClinic,areConditionsMet,-1,"A clinic must be selected.");
						break;
					case RequiredFieldName.PaymentType:
						SetRequiredComboBox(label11,comboPayType,areConditionsMet,-1,"A Payment Type must be selected.");
						break;
					case RequiredFieldName.CheckDate:
						SetRequiredTextBox(labelDateIssued,textDateIssued,areConditionsMet);
						break;
					case RequiredFieldName.PaymentAmount:
						SetRequiredTextBox(label5,textAmount,areConditionsMet);
						break;
					case RequiredFieldName.CheckNumber:
						SetRequiredTextBox(label4,textCheckNum,areConditionsMet);
						break;
					case RequiredFieldName.DepositDate:
						if(!groupBoxDeposit.Visible) {//don't set required if you can't see it
							break;
						}
						SetRequiredTextBox(labelDepositDate,validDepositDate,areConditionsMet);
						break;
					case RequiredFieldName.BatchNumber:
						if(!groupBoxDeposit.Visible) {//don't set required if you can't see it
							break;
						}
						SetRequiredTextBox(labelBatchNum,textBoxBatchNum,areConditionsMet);
						break;
					case RequiredFieldName.DepositAccountNumber:
						if(!groupBoxDeposit.Visible) {//don't set required if you can't see it
							break;
						}
						SetRequiredComboBoxPlus(labelDepositAccountNum,comboDepositAccountNum,areConditionsMet,-1,"An Auto Deposit Account Number must be selected.");
						break;
				}
			}
		}

		///<summary>Returns true if all the conditions for the RequiredField are met.</summary>
		private bool ConditionsAreMet(RequiredField requiredField) {
			List<RequiredFieldCondition> listRequiredFieldConditions=requiredField.ListRequiredFieldConditions;
			if(listRequiredFieldConditions.Count==0) {//This RequiredField is always required
				return true;
			}
			bool areConditionsMet=false;
			int previousFieldName=-1;
			for(int i=0;i<listRequiredFieldConditions.Count;i++) {
				if(areConditionsMet && (int)listRequiredFieldConditions[i].ConditionType==previousFieldName) {
					continue;//A condition of this type has already been met
				}
				if(!areConditionsMet && previousFieldName!=-1
					&& (int)listRequiredFieldConditions[i].ConditionType!=previousFieldName) {
					return false;//None of the conditions of the previous type were met
				}
				areConditionsMet=false;
				switch(listRequiredFieldConditions[i].ConditionType) {
					case RequiredFieldName.InsPayEditClinic:
						if(!PrefC.HasClinicsEnabled) {
							areConditionsMet=true;
							break;
						}
						break;
					case RequiredFieldName.DepositDate:
						if(groupBoxDeposit.Visible) {//don't set required if you can't see it
							areConditionsMet=true;
							break;
						}
						break;
					case RequiredFieldName.BatchNumber:
						if(groupBoxDeposit.Visible) {//don't set required if you can't see it
							areConditionsMet=true;
							break;
						}
						SetRequiredTextBox(labelBatchNum,textBoxBatchNum,areConditionsMet);
						break;
					case RequiredFieldName.DepositAccountNumber:
						if(groupBoxDeposit.Visible) {//don't set required if you can't see it
							areConditionsMet=true;
							break;
						}
						break;
					default://The field is not on this form
						areConditionsMet=true;
						break;
				}
				previousFieldName=(int)listRequiredFieldConditions[i].ConditionType;
			}
			return areConditionsMet;
		}

		///<summary>Puts an asterisk next to the label if the field is required and the conditions are met. If it also blank, highlights the textbox
		///background.</summary>
		private void SetRequiredTextBox(Label labelCur,System.Windows.Forms.TextBox textBoxCur,bool areConditionsMet) {
			if(areConditionsMet) {
				labelCur.Text=labelCur.Text.Replace("*","")+"*";
				if(textBoxCur.Text=="") {
					_isMissingRequiredFields=true;
					if(_isValidating) {
						_errorProvider.SetError(textBoxCur,"Text box cannot be blank.");
					}
				}
				else {
					_errorProvider.SetError(textBoxCur,"");
				}
			}
			else {
				labelCur.Text=labelCur.Text.Replace("*","");
				_errorProvider.SetError(textBoxCur,"");
			}
			if(textBoxCur.Name==textDateIssued.Name) {
				label1.Text="";//remove label saying it is an optional field
			}
			else if(textBoxCur.Name==textCheckNum.Name) {
				label10.Text="";//remove label saying it is an optional field
			}
		}

		///<summary>Puts an asterisk next to the label if the field is required and the conditions are met. If the disallowedIdx is also selected, 
		///highlights the combobox background.</summary>
		private void SetRequiredComboBox(Label labelCur,OpenPmsDental.UI.ComboBox comboBoxCur,bool areConditionsMet,int disallowedIdx,string errorMsg) {
			if(areConditionsMet) {
				labelCur.Text=labelCur.Text.Replace("*","")+"*";
				if(comboBoxCur.SelectedIndex==disallowedIdx) {
					_isMissingRequiredFields=true;
					if(_isValidating) {
						_errorProvider.SetError(comboBoxCur,Lan.g(this,errorMsg));
					}
				}
				else {
					_errorProvider.SetError(comboBoxCur,"");
				}
			}
			else {
				labelCur.Text=labelCur.Text.Replace("*","");
				_errorProvider.SetError(comboBoxCur,"");
			}
		}

		///<summary>Puts an asterisk next to the label if the field is required and the conditions are met. </summary>
		private void SetRequiredComboBoxPlus(Label labelCur,UI.ComboBox comboBoxCur,bool areConditionsMet,int disallowedIdx,string errorMsg) {
			if(areConditionsMet) {
				labelCur.Text=labelCur.Text.Replace("*","")+"*";
				if(comboBoxCur.SelectedIndex==disallowedIdx) {
					_isMissingRequiredFields=true;
					if(_isValidating) {
						MsgBox.Show(this,errorMsg);
					}
				}
			}
			else {
				labelCur.Text=labelCur.Text.Replace("*","");
			}
		}

		///<summary>Puts an asterisk next to the label if the field is required and the conditions are met. </summary>
		private void SetRequiredComboBoxClinicPicker(Label labelCur,ComboBoxClinicPicker comboBoxClinicPickerCur,bool areConditionsMet,int disallowedIdx,string errorMsg) {
			if(areConditionsMet) {
				labelCur.Text=labelCur.Text.Replace("*","")+"*";
				if(comboBoxClinicPickerCur.ClinicNumSelected==disallowedIdx) {
					_isMissingRequiredFields=true;
					if(_isValidating) {
						MsgBox.Show(this,errorMsg);
					}
				}
			}
			else {
				labelCur.Text=labelCur.Text.Replace("*","");
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			SetRequiredFields();//Required field validation
			if(textDate.Text=="") {
				MsgBox.Show(this,"Please enter a date.");
				return;
			}
			if(PIn.Date(textDate.Text).Date > DateTime.Today.Date
				&& !PrefC.GetBool(PrefName.FutureTransDatesAllowed) 
				&& !PrefC.GetBool(PrefName.AllowFutureInsPayments)) 
			{
				MsgBox.Show(this,"Payment date cannot be in the future.");
				return;
			}
			if(textCarrierName.Text=="") {
				MsgBox.Show(this,"Please enter a carrier.");
				return;
			}
			if(!textDate.IsValid()
				|| !textAmount.IsValid()
				|| !textDateIssued.IsValid()
				|| !validDepositDate.IsValid()
				|| !validDoubleDepositAmt.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(!PrefC.GetBool(PrefName.AllowFutureInsPayments) && PIn.Date(textDate.Text).Date>InsurancePaymentReads.GetNow().Date) {
				MsgBox.Show(this,"Insurance Payment Date must not be a future date.");
				return;
			}
			if(textAmount.Text=="") {
				textAmount.Text="0.00";
				return;
			}
			bool isSavedWithFieldsMissing=_isMissingRequiredFields;
			if(isSavedWithFieldsMissing) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Required fields are missing or incorrect.  Click OK to save anyway or Cancel to return and "
						+"finish payment information.")) {
					_isValidating=true;
					SetRequiredFields();
					return;
				}
			}
			//Purposefully get the selected DefNum which could be a PK for a hidden def.
			long defNumPaymentType=comboPayType.GetSelectedDefNum();
			if(defNumPaymentType==0) {
				MsgBox.Show(this,"Payment type is required.");
				return;
			}
			//Create an Auto Deposit if the claim payment is new or does not have an attached Auto Deposit. 
			//Auto deposits will NOT be made for Payment Types marked 'N' (not selected for deposit).
			Def defPaymentType=Defs.GetDef(DefCat.InsurancePaymentType,defNumPaymentType);
			if(defPaymentType==null) {
				MsgBox.Show(this,"The payment type of this insurance payment no longer exists. Choose one, then save again.");
				return;
			}
			bool isDepositNeeded=_hasAutoDeposit && !_isAutoDepositDeleted && _depositOld==null && defPaymentType.ItemValue.ToLower()!="n";
			if(isDepositNeeded || (_depositOld!=null && _depositOld.DepositNum==_depositNumInserted)) {//Checked here, stored below once nothing can stop the save any more.
				Deposit depositCur=GetDepositCur();
				//Double check that there is a valid date entered into the form before trying to insert the deposit into the database.
				if(depositCur.DateDeposit.Year < 1880) {
					MsgBox.Show(this,"Please enter a valid Auto Deposit Date.");
					return;
				}
				if(!Security.IsAuthorized(EnumPermType.DepositSlips,depositCur.DateDeposit)) {
					return;
				}
			}
			double amt=PIn.Double(textAmount.Text);
			if(isDepositNeeded && !IsNew && !CompareDouble.IsEqual(PIn.Double(validDoubleDepositAmt.Text),amt)) {//ClaimPayments.Update refuses it, after the deposit is stored
				MessageBox.Show(Lans.g("ClaimPayments","Not allowed to change the amount on checks attached to deposits."));
				return;
			}
			if(IsNew){
				//prevents backdating of initial check
				if(!Security.IsAuthorized(EnumPermType.InsPayCreate,PIn.Date(textDate.Text))){
					return;
				}
				//prevents attaching claimprocs with a date that is older than allowed by security.
			}
			else{
				//Editing an old entry will already be blocked if the date was too old, and user will not be able to click OK button.
				//This catches it if user changed the date to be older.
				if(IsFinalizePayment) {//finalizing a claim payment should use the InsPayCreate permission, not InsPayEdit
					if(!Security.IsAuthorized(EnumPermType.InsPayCreate,PIn.Date(textDate.Text))) {
						return;
					}
				}
				else {
					if(!Security.IsAuthorized(EnumPermType.InsPayEdit,PIn.Date(textDate.Text))) {
						return;
					}
				}
				//Check that the attached payments match the payment amount.
				if(!TryGetTotalAttached(out double insPayTotal)) {
					return;
				}
				if(!CompareDouble.IsEqual(insPayTotal,amt)) {
					if(MsgBox.Show(this,MsgBoxButtons.OKCancel,"Amount entered does not match Total Payments attached.\r\n"
						+"If you choose to continue, this insurance payment will be flagged as a partial payment, which will affect reports.\r\n"
						+"Click OK to continue, or click Cancel to edit Amount."))
					{
						ClaimPaymentCur.IsPartial=true;
					}
					else {
						//FormClaimPayBatch will set IsPartial back to false.
						return;
					}
				}
			}
			#region Automatic Deposit
			//The deposit must be stored first as the claimpayment FK's to deposit. The deposit cannot be updated in this form, that is handled by the edit button.
			OpenPmsDentalBusiness.Api.ClaimPaymentAutoDeposit autoDeposit=null;
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: saved with the insurance payment, in one call that leaves no deposit behind when the payment is refused
				Deposit depositCur=GetDepositCur();
				bool isAmountChanged=_depositOld!=null && !CompareDouble.IsEqual(depositCur.Amount,_depositOld.Amount);
				if(isDepositNeeded || (!_isAutoDepositDeleted && isAmountChanged && HasAutoDeposit())) {
					if(!ClaimPaymentsRouted.IsAutoDepositServed()) {
						MsgBox.Show(this,"The insurance payment's automatic deposit is saved by the OpenPMS API, which does not offer it yet. Nothing was saved.");
						return;
					}
					autoDeposit=DepositSaves.ToAutomatic(isDepositNeeded ? depositCur : _depositOld);
				}
			}
			else if(isDepositNeeded) {
				_depositOld=GetDepositCur();
				_depositNumInserted=Deposits.Insert(_depositOld);//If the payment can't be stored, the next Save goes on with this deposit, and Cancel removes it.
				ClaimPaymentCur.DepositNum=_depositNumInserted;
				SecurityLogs.MakeLogEntry(EnumPermType.DepositSlips,0
					,Lan.g(this,"Auto Deposit created via the Edit Insurance Payment window:")+" "+_depositOld.DateDeposit.ToShortDateString()
					+" "+Lan.g(this,"New")+" "+_depositOld.Amount.ToStringNetFx("c"));
			}
			else if(!_isAutoDepositDeleted && _depositOld!=null) {
				Deposit depositCur=GetDepositCur();
				bool isAmountChanged=!CompareDouble.IsEqual(depositCur.Amount,_depositOld.Amount);
				if(_depositOld.DepositNum==_depositNumInserted || (isAmountChanged && HasAutoDeposit())) {
					//The autogenerated deposit needs the amounts changed before we continue. 
					Deposits.Update(depositCur,_depositOld);//only what is changed here
					if(isAmountChanged) {
						SecurityLogs.MakeLogEntry(EnumPermType.DepositSlips,0
							,Lan.g(this,"Auto Deposit changed via the Edit Insurance Payment window:")+" "+depositCur.DateDeposit.ToShortDateString()
							+" "+_depositOld.Amount.ToStringNetFx("c")+" "+Lan.g(this,"to")+" "+depositCur.Amount.ToStringNetFx("c"));
					}
					_depositOld=depositCur;
				}
			}
			#endregion
			if(PrefC.HasClinicsEnabled) {
				ClaimPaymentCur.ClinicNum=comboClinic.GetClinicNumToStore(ClaimPaymentCur.ClinicNum);
			}
			ClaimPaymentCur.PayType=defPaymentType.DefNum;
			if(comboPayGroup.SelectedIndex!=-1) {//If they didn't select anything, leave what was originally there
				ClaimPaymentCur.PayGroup=_listDefsClaimPaymentGroups[comboPayGroup.SelectedIndex].DefNum;
			}
			ClaimPaymentCur.CheckDate=PIn.Date(textDate.Text);
			ClaimPaymentCur.DateIssued=PIn.Date(textDateIssued.Text);
			ClaimPaymentCur.CheckAmt=PIn.Double(textAmount.Text);
			ClaimPaymentCur.CheckNum=textCheckNum.Text;
			ClaimPaymentCur.BankBranch=textBankBranch.Text;
			ClaimPaymentCur.CarrierName=textCarrierName.Text;
			ClaimPaymentCur.Note=textNote.Text;
			//CLAIMS-MOVE-7: with the claims area served, the payment through createClaimPayment or updateClaimPayment, which write its security log
			//(InsPayCreate on a just-made payment's first save, as IsCreateLogEntry) and move its claim procedures' dates with a changed CheckDate
			//(SynchDateCP, G21); the window then writes neither.
			bool isLogTheApis=ClaimPaymentsRouted.IsLogTheApis();
			bool isMissingToldToApi=isSavedWithFieldsMissing && isLogTheApis && OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.AreTaken();//with the save, whose line it is then
			if(IsNew) {
				try{
					ClaimPaymentsRouted.Insert(ClaimPaymentCur,autoDeposit,isMissingToldToApi);//error thrown if trying to change amount and already attached to a deposit.
				}
				catch(ApplicationException ex){
					IsChangedElsewhere|=ex.InnerException is OpenPmsDentalBusiness.Api.ApiException apiExceptionSince
						&& (apiExceptionSince.Code==OpenPmsDentalBusiness.Api.Ledger.MoneySaves.CodeChangedSince || apiExceptionSince.Code==OpenPmsDentalBusiness.Api.Ledger.MoneySaves.CodeDeletedSince);
					IsMaybeSaved|=ex.InnerException is OpenPmsDentalBusiness.Api.ApiException apiException && OpenPmsDentalBusiness.Api.Ledger.MoneySaves.IsMaybeUnfinished(apiException);
					MessageBox.Show(ex.Message);
					return;
				}
				if(!isLogTheApis)
				SecurityLogs.MakeLogEntry(EnumPermType.InsPayCreate,0,
					Lan.g(this,"Carrier Name: ")+ClaimPaymentCur.CarrierName+", "
					+Lan.g(this,"Total Amount: ")+ClaimPaymentCur.CheckAmt.ToStringNetFx("c")+", "
					+Lan.g(this,"Check Date: ")+ClaimPaymentCur.CheckDate.ToShortDateString()+", "//Date the check is entered in the system (i.e. today)
					+RecordReferenceText.Of(RecordKind.InsPayment,ClaimPaymentCur.ClaimPaymentNum));//NAMES-2: the reference form
				}
			else {
				try {
					ClaimPaymentsRouted.Update(ClaimPaymentCur,autoDeposit:autoDeposit,isWithFieldsMissing:isMissingToldToApi,claimPaymentRead:_claimPaymentOld);//error thrown if trying to change amount and already attached to a deposit.
				}
				catch(ApplicationException ex) {
					IsChangedElsewhere|=ex.InnerException is OpenPmsDentalBusiness.Api.ApiPreconditionFailedException;
					MessageBox.Show(ex.Message);
					return;
				}
				if(isLogTheApis) {
					//The API's update wrote it.
				}
				else if(IsCreateLogEntry) { //need a InsPayCreate Log entry because it just was pre-inserted.
					SecurityLogs.MakeLogEntry(EnumPermType.InsPayCreate,0,
						Lan.g(this,"Carrier Name: ")+ClaimPaymentCur.CarrierName+", "
						+Lan.g(this,"Total Amount: ")+ClaimPaymentCur.CheckAmt.ToStringNetFx("c")+", "
						+Lan.g(this,"Check Date: ")+ClaimPaymentCur.CheckDate.ToShortDateString()+", "//Date the check is entered in the system (i.e. today)
						+RecordReferenceText.Of(RecordKind.InsPayment,ClaimPaymentCur.ClaimPaymentNum));//NAMES-2: the reference form
				}
				else {
					SecurityLogs.MakeLogEntry(EnumPermType.InsPayEdit,0,
						Lan.g(this,"Carrier Name: ")+ClaimPaymentCur.CarrierName+", "
						+Lan.g(this,"Previous Amount: ")+_claimPaymentOld.CheckAmt.ToStringNetFx("c")+", "
						+Lan.g(this,"New Amount: ")+ClaimPaymentCur.CheckAmt.ToStringNetFx("c")+", "
						+Lan.g(this,"Check Date: ")+ClaimPaymentCur.CheckDate.ToShortDateString()+", "//Date the check is entered in the system
						+RecordReferenceText.Of(RecordKind.InsPayment,ClaimPaymentCur.ClaimPaymentNum));//NAMES-2: the reference form
				}
			}
			if(!isLogTheApis) {
				ClaimProcs.SynchDateCP(ClaimPaymentCur.ClaimPaymentNum,ClaimPaymentCur.CheckDate);
			}
			if(isSavedWithFieldsMissing && !isMissingToldToApi) {//Only for a save that went through; it belongs to the payment and to no patient, as the lines above.
				SecurityLogs.MakeLogEntry(EnumPermType.RequiredFields,0,"Saved claim payment with required fields missing.",ClaimPaymentCur.ClaimPaymentNum,DateTime.MinValue);
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>What the company of a card that was run in this window has answered; "" for none. It is only in the note until Save.</summary>
		private string GetCardNote() {
			int lengthBefore=_claimPaymentOld.ProcessorNote?.Length??0;
			string processorNote=ClaimPaymentCur.ProcessorNote??"";
			return processorNote.Length<=lengthBefore ? "" : processorNote.Substring(lengthBefore).Trim();
		}

		///<summary>False to stay open: a card was run here, and what is known of it would be gone with the note. When the program logs off by itself nobody is asked, and the text waits for the user.</summary>
		private bool IsCloseWithoutCardNoteConfirmed(FormClosingEventArgs e) {
			string cardNote=GetCardNote();
			if(cardNote=="") {
				return true;
			}
			if(PatientNoteL.IsLogOffForced) {
				PatientNoteL.Tell((IsMaybeSaved ? Lan.g(this,"A card was run for an insurance payment, and it isn't known whether the payment was saved. A charge is not taken back.")
					: Lan.g(this,"A card was run for an insurance payment, and the payment was not saved. A charge is not taken back."))+"\r\n"+textCarrierName.Text+", "+textAmount.Text+"\r\n\r\n"
					+cardNote);
				return true;
			}
			if(e.CloseReason!=CloseReason.UserClosing) {
				return true;
			}
			return MessageBox.Show(this,Lan.g(this,"A card was run in this window. What the card company answered is only in the note, and it is lost without Save. A charge is not taken back. "
				+"Close the window without saving all the same?"),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		private void FormClaimPayEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult!=DialogResult.Cancel){
				return;
			}
			if(e.CloseReason==CloseReason.UserClosing && !LedgerL.IsCloseConfirmed(this,IsMaybeSaved)) {
				e.Cancel=true;
				return;
			}
			if((!IsMaybeSaved || PatientNoteL.IsLogOffForced) && !IsCloseWithoutCardNoteConfirmed(e)) {//else the question above was that one
				e.Cancel=true;
				return;
			}
			ClaimPaymentCur=_claimPaymentOld;//first: whoever opened the window gets it back also when the delete below fails
			if(_depositNumInserted!=0 && Deposits.DeleteIfEmpty(_depositNumInserted)) {//Stored for an insurance payment that then could not be saved.
				SecurityLogs.MakeLogEntry(EnumPermType.DepositSlips,0
					,Lan.g(this,"Auto Deposit removed, the insurance payment was not saved:")+" "+_depositOld.DateDeposit.ToShortDateString()+" "+_depositOld.Amount.ToStringNetFx("c"));
				_depositNumInserted=0;
			}
		}

	}
}