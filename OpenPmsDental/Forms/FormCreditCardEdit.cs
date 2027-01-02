using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using PayPlan=OpenPmsDentalBusiness.PayPlan;

namespace OpenPmsDental {
	public partial class FormCreditCardEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private Patient _patient;
		///<summary>The plans that the recurring charge may pay, as the combo box has them after None.</summary>
		private List<(long payPlanNum,string text)> _listPayPlans;
		private CreditCard _creditCard;
		public CreditCard CreditCardCur;
		///<summary>True if EdgeExpress is enabled.  Recurring charge section will show if using EdgeExpress.</summary>
		private bool _isEdgeExpressEnabled;
		///<summary>True if X-Charge is enabled.  Recurring charge section will show if using X-Charge.</summary>
		private bool _isXChargeEnabled;
		///<summary>True if PayConnect is enabled.  Recurring charge section will show if using PayConnect.</summary>
		private bool _isPayConnectEnabled;
		///<summary>True if PaySimple is enabled.  Recurring charge section will show if using PaySimple.</summary>
		private bool _isPaySimpleEnabled;
		///<summary>25.4: true if Global Payments V2 (ProgramName.MeetInTheCloud) is enabled.  Recurring charge section will show if using it: recurring
		///charges run on cards saved through it, and it can't be enabled together with X-Charge or Global Payments V1.</summary>
		private bool _isGlobalPaymentsV2Enabled;
		/// <summary></summary>
		private bool _isDuplicate;
		///<summary>MA-ROUTE-LEDGER: the questions this window has asked and that were answered with Yes.</summary>
		private readonly HashSet<string> _hashSetAnswered=new HashSet<string>();
		public FormCreditCardEdit(Patient patient, bool isDuplicate=false) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<CreditCard>(textAddress,nameof(CreditCard.Address));
			_textLimits.Set<CreditCard>(textCardNumber,nameof(CreditCard.CCNumberMasked));
			_textLimits.Set<CreditCard>(textZip,nameof(CreditCard.Zip));
			_textLimits.Set<CreditCard>(textNote,nameof(CreditCard.Note));
			Lan.F(this);
			_patient=patient;
			_isEdgeExpressEnabled=Programs.IsEnabled(ProgramName.EdgeExpress);
			_isXChargeEnabled=Programs.IsEnabled(ProgramName.Xcharge);
			_isPayConnectEnabled=Programs.IsEnabled(ProgramName.PayConnect);
			_isPaySimpleEnabled=Programs.IsEnabled(ProgramName.PaySimple);
			_isGlobalPaymentsV2Enabled=Programs.IsEnabled(ProgramName.MeetInTheCloud);
			_isDuplicate=isDuplicate;
		}

		private void FormCreditCardEdit_Load(object sender,EventArgs e) {
			if(!Reads_Open()) {
				Fill();
			}
		}

		private void Fill() {
			_creditCard=CreditCardCur.Copy();
			if(PrefC.HasClinicsEnabled) {
				string abbrCardClinic=Lan.g(this,"None");
				if(CreditCardCur.ClinicNum > 0) {
					abbrCardClinic=Clinics.GetAbbr(CreditCardCur.ClinicNum);
				}
				textClinic.Text=abbrCardClinic;
				labelClinic.Visible=true;
				textClinic.Visible=true;
			}
			FillFrequencyCombos();
			FillData();
			FillPayTypeCombo();
			checkExcludeProcSync.Checked=CreditCardCur.ExcludeProcSync;
			if((_isEdgeExpressEnabled || _isXChargeEnabled || _isPayConnectEnabled || _isPaySimpleEnabled || _isGlobalPaymentsV2Enabled) 
				&& (!CreditCardCur.IsXWeb() && !CreditCardCur.IsPayConnectPortal())) 
			{//Get recurring payment plan information if using a card processor with recurring charges and the card is not from XWeb or PayConnectPortal.
				_listPayPlans=SavedCardsRead==null ? ReadPayPlans() : SavedCardsRead.ListPayPlans;
				comboPaymentPlans.Items.Add("None");
				comboPaymentPlans.SelectedIndex=0;
				for(int i=0;i<_listPayPlans.Count;i++) {
					comboPaymentPlans.Items.Add(_listPayPlans[i].text);
					if(_listPayPlans[i].payPlanNum==CreditCardCur.PayPlanNum) {
						comboPaymentPlans.SelectedIndex=i+1;
					}
				}
				groupProcedures.Visible=true;
				FillProcs();
				checkExcludeProcSync.Visible=false;
				UpdateFrequencyText();
				EnableFrequencyControls();
			}
			else {//This will hide the recurring section and change the window size.
				groupRecurringCharges.Visible=false;
				groupChargeFrequency.Visible=false;
				//UI-12: the band from the recurring group's top to the bottom bar goes (no longer a literal 486): the buttons, anchored to the bottom,
				//come up to where the group started, the grid's gap under the card's fields.
				this.ClientSize=new System.Drawing.Size(this.ClientSize.Width,this.ClientSize.Height-(butSave.Top-groupRecurringCharges.Top));
			}
			if(_isPaySimpleEnabled && !CreditCardCur.IsNew) {
				labelAcctType.Visible=true;
				textAccountType.Visible=true;
				textExpDate.ReadOnly=true;
				textZip.ReadOnly=true;
			}
			if(_isPayConnectEnabled && !CreditCardCur.IsNew) {
				textExpDate.ReadOnly=true;
			}
			checkChrgWithNoBal.Checked=CreditCardCur.CanChargeWhenNoBal;
			//Only visible if preference is on.
			checkChrgWithNoBal.Visible=PrefC.GetBool(PrefName.RecurringChargesAllowedWhenNoPatBal);
			checkIsRecurringActive.Checked=CreditCardCur.IsRecurringActive;
			Plugins.HookAddCode(this,"FormCreditCardEdit.Load_end",_patient);
		}

		private List<(long payPlanNum,string text)> ReadPayPlans() {
			List<PayPlan> listPayPlans=PayPlans.GetValidPlansNoIns(_patient.PatNum);
			List<PayPlanCharge> listPayPlanCharges=PayPlanCharges.GetForPayPlans(listPayPlans.Select(x => x.PayPlanNum).ToList());
			return listPayPlans.Select(x => (x.PayPlanNum,PayPlans.GetTotalCost(x.PayPlanNum,listPayPlanCharges).ToStringNetFx("F")+"  "+Patients.GetPat(x.PatNum).GetNameFL())).ToList();
		}

		private void FillFrequencyCombos() {
			comboFrequency.Items.AddEnums<DayOfWeekFrequency>();
			comboDays.Items.AddEnums<DayOfWeek>();
			//Set Defaults
			comboFrequency.SetSelectedEnum(DayOfWeekFrequency.Every);
			comboDays.SelectedIndex=(int)DayOfWeek.Monday;
		}

		private void FillData() {
			if(CreditCardCur.IsNew) { 
				return; 
			}
			textCardNumber.Text=CardNumberMask.Mask(CreditCardCur.CCNumberMasked);
			textAddress.Text=CreditCardCur.Address;
			if(CreditCardCur.CCExpiration.Year>1800) {
				textExpDate.Text=CreditCardCur.CCExpiration.ToString("MMyy");
			}
			textZip.Text=CreditCardCur.Zip;
			//25.1: the cardholder name PayConnect returned when the card was added. Read-only, shown only when there is one.
			if(!string.IsNullOrWhiteSpace(CreditCardCur.CardHolderName)) {
				textCardHolderName.Text=CreditCardCur.CardHolderName;
				labelCardHolderName.Visible=true;
				textCardHolderName.Visible=true;
			}
			if(_isEdgeExpressEnabled || _isXChargeEnabled || _isPayConnectEnabled || _isPaySimpleEnabled || _isGlobalPaymentsV2Enabled) {//Only fill information if using X-Charge, PayConnect, PaySimple, or Global Payments V1 or V2.
				if(CreditCardCur.ChargeAmt>0) {
					textChargeAmt.Text=CreditCardCur.ChargeAmt.ToStringNetFx("F");
				}
				if(CreditCardCur.DateStop.Year>1880) {
					textDateStop.Text=CreditCardCur.DateStop.ToShortDateString();
				}
				textNote.Text=CreditCardCur.Note;
				if(CreditCardCur.ChargeFrequency!="") {//No charge frequency set
					if(CreditCards.GetFrequencyType(CreditCardCur.ChargeFrequency)==ChargeFrequencyType.FixedDayOfMonth) {
						//No need to change check as it is FixedDayOfMonth default
						textDayOfMonth.Text=CreditCards.GetDaysOfMonthForChargeFrequency(CreditCardCur.ChargeFrequency);
					}
					else {//FixedDayOfWeek
						radioWeekDay.Checked=true;
						comboFrequency.SelectedIndex=(int)CreditCards.GetDayOfWeekFrequency(CreditCardCur.ChargeFrequency);
						comboDays.SelectedIndex=(int)CreditCards.GetDayOfWeek(CreditCardCur.ChargeFrequency);
					}
				}
				if(CreditCardCur.DateStart.Year>1880) {
					textDateStart.Text=CreditCardCur.DateStart.ToShortDateString();
					UpdateTextNextChargeDate();
				}
			}
			if(_isPaySimpleEnabled) {
				textAccountType.Text=CreditCardCur.IsPaySimpleACH() ? Lans.g(this,"ACH") : Lans.g(this,"Credit Card");
			}
			textPreviousStartDate.Text=_creditCard.DateStart.ToShortDateString();
		}

		private void FillProcs() {
			listProcs.Items.Clear();
			if(String.IsNullOrEmpty(CreditCardCur.Procedures)) {
				return;
			}
			string[] stringArrayProcCodes=CreditCardCur.Procedures.Split(new char[] { ',' },StringSplitOptions.RemoveEmptyEntries);
			for(int i=0;i<stringArrayProcCodes.Length;i++) {
				listProcs.Items.Add(stringArrayProcCodes[i]+"- "+ProcedureCodes.GetLaymanTerm(ProcedureCodes.GetProcCode(stringArrayProcCodes[i]).CodeNum));
			}
		}

		private void FillPayTypeCombo() {
			comboPaymentType.Items.AddDefNone(Lan.g(this,"Use Default"));
			comboPaymentType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaymentTypes,true));
			comboPaymentType.SetSelectedDefNum(CreditCardCur.PaymentType);
		}

		private bool VerifyData() {
			if(textCardNumber.Text.Trim().Length<5) {
				MsgBox.Show(this,"Invalid Card Number.");
				return false;
			}
			if(CardNumberMask.IsTooLong(textCardNumber.Text)) {//With the expiration date or the security code behind it: which digits are the number is not known.
				MsgBox.Show(this,"The Card Number has more digits than a card number. Enter the card number only.");
				return false;
			}
			try {
				if(Regex.IsMatch(textExpDate.Text,@"^\d\d[/\- ]\d\d$")) {//08/07 or 08-07 or 08 07
					CreditCardCur.CCExpiration=new DateTime(Convert.ToInt32("20"+textExpDate.Text.Substring(3,2)),Convert.ToInt32(textExpDate.Text.Substring(0,2)),1);
					}
				else if(Regex.IsMatch(textExpDate.Text,@"^\d{4}$")) {//0807
					CreditCardCur.CCExpiration=new DateTime(Convert.ToInt32("20"+textExpDate.Text.Substring(2,2)),Convert.ToInt32(textExpDate.Text.Substring(0,2)),1);
				}
				else if(!CreditCardCur.IsPaySimpleACH()) {
					MsgBox.Show(this,"Expiration format invalid.");
					return false;
				}
			}
			catch {
				MsgBox.Show(this,"Expiration format invalid.");
				return false;
			}
			if(textDateStop.Text.Trim()!="" && PIn.Date(textDateStart.Text)>PIn.Date(textDateStop.Text)) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The recurring charge start date is after the stop date.  Continue?")) {
					return false;
				}
				_hashSetAnswered.Add(CreditCardSaves.CodeStopBeforeStart);
			}
			if(_isEdgeExpressEnabled || _isXChargeEnabled || _isPayConnectEnabled || _isPaySimpleEnabled || _isGlobalPaymentsV2Enabled) {//Only validate recurring setup if using X-Charge, PayConnect, PaySimple, or Global Payments V1 or V2.
				if(textDateStart.Text.IsNullOrEmpty() && !textChargeAmt.Text.IsNullOrEmpty()){
					MsgBox.Show(this,"Please enter a Date Start first.");
					return false;
				}
				if(!ValidateDateStartAndStop() || !textChargeAmt.IsValid()){
					MsgBox.Show(this,"Please fix data entry errors first.");
					return false;
				}
				DateTime dateTimeStop;
				bool isDateStopValid=DateTime.TryParse(textDateStop.Text, out dateTimeStop);
				if(!isDateStopValid || dateTimeStop==null || dateTimeStop==new DateTime()) {
					textDateStop.Text="";
				}
				if((textChargeAmt.Text=="" && comboPaymentPlans.SelectedIndex>0)
					|| (textChargeAmt.Text=="" && textDateStart.Text.Trim()!="")
					|| (!textChargeAmt.Text.IsNullOrEmpty() && PIn.Double(textChargeAmt.Text)<=0))
				{
					MsgBox.Show(this,"You need a positive charge amount for recurring charges.");
					return false;
				}
				if(textChargeAmt.Text!="" && textDateStart.Text.Trim()=="") {
					MsgBox.Show(this,"You need a start date for recurring charges.");
					return false;
				}
				if(radioDayOfMonth.Checked && textDayOfMonth.Text=="" && textDateStart.Text!="") {
					MsgBox.Show(this,"You must select at least one date for recurring charges when Fixed day(s) of month is checked.");
					return false;
				}
			}
			return true;
		}

		private void textDayOfMonth_TextChanged(object sender,EventArgs e) {
			textDateStart.Text="";
			UpdateFrequencyText();
			UpdateTextNextChargeDate();
		}

		private void comboFrequency_SelectionChangeCommitted(object sender,EventArgs e) {
			textDateStart.Text="";
			UpdateFrequencyText();
			UpdateTextNextChargeDate();
		}

		private void comboDays_SelectionChangeCommitted(object sender,EventArgs e) {
			textDateStart.Text="";
			UpdateFrequencyText();
			UpdateTextNextChargeDate();
		}

		private void radioDayOfMonth_CheckedChanged(object sender,EventArgs e) {
			textDateStart.Text="";
			UpdateFrequencyText();
			EnableFrequencyControls();
			UpdateTextNextChargeDate();
		}

		//Calculates the next date the patient will be charged, and displays it in the text box
		private void UpdateTextNextChargeDate() {
			if(!ValidateDateStartAndStop()) {
				textNextChargeDate.Text="";
				return;
			}
			string frequency=GetFormattedChargeFrequency();
			DateTime.TryParse(textDateStart.Text, out DateTime dateStart);
			DateTime.TryParse(textDateStop.Text, out DateTime dateStop);
			DateTime nextChargeDate=RecurringCharges.CalculateNextChargeDate(frequency, dateStart, dateStop);
			//If date start is less than today, blank next charge date, if it is not new or equal to the prior start date.
			if(dateStart<DateTime.Today && _creditCard.DateStart!=DateTime.MinValue && (_creditCard.DateStart!=dateStart||_creditCard.ChargeFrequency.IsNullOrEmpty())){
				nextChargeDate=DateTime.MinValue;
			}
			textNextChargeDate.Value=nextChargeDate;
		}

		///<summary>This is an additional validation method for the case where we are editing a credit card with a recurring charge.</summary>
		public bool IsUpdatedFrequencyValid() {
			bool isValid=true;
			if(textDateStart.Text==_creditCard.DateStart.ToShortDateString() 
				&& GetFormattedChargeFrequency()==_creditCard.ChargeFrequency) 
			{
				return isValid;
			}
			if(textDateStart.Text.IsNullOrEmpty() && textDateStop.Text.IsNullOrEmpty() && textChargeAmt.Text.IsNullOrEmpty()) {
				return isValid;
			}
			//if(!ValidateDateStartAndStop()) {
			//	MessageBox.Show(Lans.g(this, "Start Date or Stop Date is invalid. Start Date is required, Stop Date must be valid or blank."));
			//	isValid=false;
			//	return isValid;
			//}
			string message="";
			//If dateStart is not empty, and is not valid return.
			if(!textDateStart.Text.IsNullOrEmpty() && !textDateStart.IsValid()) {
				message+=Lans.g(this, "Start Date is Invalid.")+'\n';
				isValid=false;
			}			
			//If dateStop is not empty, and is not valid return
			if(!textDateStop.Text.IsNullOrEmpty() && !textDateStop.IsValid()) {
				message+=Lans.g(this, "Stop Date is Invalid.")+'\n';
				isValid=false;
			}
			if(radioDayOfMonth.Checked && textDayOfMonth.Text.IsNullOrEmpty()) {
				message+=Lans.g(this, "Frequency Required.")+'\n';
				isValid=false;
			}
			if(radioWeekDay.Checked && (comboDays.SelectedIndex<0 || comboFrequency.SelectedIndex<0)) {
				message+=Lans.g(this, "Must choose a day.")+'\n';
				isValid=false;
			}
			//Case where charge hasnt been set up previously.
			if(_creditCard.DateStart.Year<1880 || _creditCard.ChargeFrequency=="") {
				if(!isValid) {
					MessageBox.Show(message);
				}
				return isValid;
			}
			//Date Start can be earlier than today, if this is a new charge. Must be valid so far or this could throw an exception.
			if(isValid && !textDateStart.Text.IsNullOrEmpty() && DateTime.Parse(textDateStart.Text)<DateTime.Today) {
				message+=Lans.g(this, "Start date is invalid. Must be today or later.");
				isValid=false;
			}
			if(!isValid) {
				MessageBox.Show(message);
			}
			return isValid;
		}

		private void EnableFrequencyControls() {
			comboDays.Enabled=radioWeekDay.Checked;
			comboFrequency.Enabled=radioWeekDay.Checked;
			textDayOfMonth.Enabled=radioDayOfMonth.Checked;
			butAddDay.Enabled=radioDayOfMonth.Checked;
			butClearDayOfMonth.Enabled=radioDayOfMonth.Checked;
		}

		private void UpdateFrequencyText() {
			if(radioDayOfMonth.Checked) {
				string daysOfMonth=textDayOfMonth.Text;
				if(daysOfMonth=="") {
					labelFrequencyInWords.Text="";
					return;
				}
				List<string> listDays=daysOfMonth.Split(',').ToList();
				string daysFormatted="";
				for(int i=0;i<listDays.Count;i++) {
					if(listDays.Count > 2 && i > 0) {
						daysFormatted+=",";
					}
					if(listDays.Count >= 2 && i==listDays.Count-1) {
						daysFormatted+=" "+Lan.g(this,"and");
					}
					daysFormatted+=" "+Lan.g("OrdinalIndicators",listDays[i].Trim()+MiscUtils.GetOrdinalIndicator(listDays[i].Trim()));
				}
				labelFrequencyInWords.Text=daysFormatted+" "+Lan.g(this,"day of the month");
			}
			else {//radioWeekDay
				string frequency=comboFrequency.Items.GetTextShowingAt(comboFrequency.SelectedIndex);
				string dayOfWeek=comboDays.Items.GetTextShowingAt(comboDays.SelectedIndex);
				labelFrequencyInWords.Text=frequency+" "+dayOfWeek+" "+Lan.g(this,"of the month");
			}
		}

		//Returns true if start date is a valid date, and stop date is blank or a valid date.
		private bool ValidateDateStartAndStop() {
			DateTime dateTimeStart;
			DateTime.TryParse(textDateStart.Text, out dateTimeStart);
			if((textDateStart.Text.IsNullOrEmpty()	|| textDateStart.Text!=_creditCard.DateStart.ToShortDateString()) &&_creditCard.DateStart.Year>=1880) {
				textPreviousStartDate.Visible=true;
				labelPreviousStartDate.Visible=true;
			}
			else {
				textPreviousStartDate.Visible=false;
				labelPreviousStartDate.Visible=false;
			}
			if(textDateStart.Text.IsNullOrEmpty() && textDateStop.Text.IsNullOrEmpty() && textChargeAmt.Text.IsNullOrEmpty()) {
				return true;
			}
			//Date Start is required
			if(dateTimeStart==null || dateTimeStart.Year<1880) {
				return false;
			}
			//Date Stop may be blank or default, or be a valid date.
			if(textDateStop.Text.IsNullOrEmpty()||textDateStop.Text==DateTime.MinValue.ToShortDateString()) {
				return true;
			}
			DateTime dateTimeStop;
			DateTime.TryParse(textDateStop.Text, out dateTimeStop);
			if((dateTimeStop==null || dateTimeStop.Year<1880 )&& !textDateStop.Text.IsNullOrEmpty()) {
				return false;
			}
			return true;
		}

		private void butAddDay_Click(object sender,EventArgs e) {
			List<string> listDaysOfMonth=new List<string>();
			for(int i=1;i<=31;i++) {
				listDaysOfMonth.Add(i.ToString());
			}
			InputBoxParam inputBoxParam=new InputBoxParam();
			inputBoxParam.InputBoxType_=InputBoxType.ComboSelect;
			inputBoxParam.LabelText=Lans.g(this,"Day of month");
			inputBoxParam.ListSelections=listDaysOfMonth;
			inputBoxParam.SizeParam=new System.Windows.Size(75,21);
			InputBox inputBox=new InputBox(inputBoxParam);
			inputBox.Text=Lans.g(this,"Select Day");
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return;
			}
			int selectedDay=inputBox.SelectedIndex+1;
			List<int> listCurrentDays=textDayOfMonth.Text.Split(new char[] { ',' },StringSplitOptions.RemoveEmptyEntries)
				.Select(x => PIn.Int(x.Trim())).ToList();
			if(listCurrentDays.Contains(selectedDay)) {
				MsgBox.Show(this,"The selected date has already been added.");
				return;
			}
			listCurrentDays.Add(selectedDay);
			listCurrentDays.Sort();
			textDayOfMonth.Text=string.Join(", ",listCurrentDays);
		}

		private void butClearDayOfMonth_Click(object sender,EventArgs e) {
			textDayOfMonth.Text="";
		}

		private string GetFormattedChargeFrequency() {
			if(textDateStart.Text=="" && CreditCardCur.ChargeFrequency=="") {
				return "";
			}
			if(radioDayOfMonth.Checked) {
				return ((int)ChargeFrequencyType.FixedDayOfMonth).ToString()
					+"|"+textDayOfMonth.Text;
			}
			else {//radioWeekDay
				return ((int)ChargeFrequencyType.FixedWeekDay).ToString()
					+"|"+comboFrequency.SelectedIndex+"|"+comboDays.SelectedIndex;//comboFrequency see enum DayOfWeekFrequency
			}
		}

		private void butClear_Click(object sender,EventArgs e) {
			//Only clear text boxes for recurring charges group.
			textChargeAmt.Text="";
			textDateStart.Text="";
			textDateStop.Text="";
			textNote.Text="";
		}

		private void butToday_Click(object sender,EventArgs e) {
			if(textDayOfMonth.Text=="" && radioDayOfMonth.Checked) {
				textDayOfMonth.Text=DateTime.Today.Day.ToString();
			}
			textDateStart.Text=DateTime.Today.ToShortDateString();
			UpdateTextNextChargeDate();
		}

		private void textDateStart_Leave(object sender,EventArgs e) {
			if(radioWeekDay.Checked) {
				UpdateTextNextChargeDate();
				return;
			}
			string textDateStartCopy=textDateStart.Text;//Copy textDateStart.Text to fill textDateStart field after textDayOfMonth_TextChanged() clears it
			DateTime dateStart=PIn.Date(textDateStart.Text);
			if(dateStart.Year < 1880 || textDayOfMonth.Text!="") {//if invalid date or if they already have something in the day of the month text
				UpdateTextNextChargeDate();
				return;
			}
			textDayOfMonth.Text=dateStart.Date.Day.ToString();
			UpdateTextNextChargeDate();
			textDateStart.Text=textDateStartCopy;
		}

		private void textDateStop_Leave(object sender,EventArgs e) { 
			UpdateTextNextChargeDate();
		}

		private void butAddProc_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK) {
				return;
			}
			string procCode=ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected);
			List<string> listProcsOnCards=CreditCardCur.Procedures.Split(new string[] { "," },StringSplitOptions.RemoveEmptyEntries).ToList();
			//If the procedure is already attached to this card, return without adding the procedure again
			if(listProcsOnCards.Exists(x => x==procCode)) {
				return;
			}
			//Warn if attached to a different active card for this patient
			if(SavedCardsRead==null ? CreditCards.ProcLinkedToCard(CreditCardCur.PatNum,procCode,CreditCardCur.CreditCardNum) : SavedCardsRead.IsProcLinkedToOtherCard(procCode,CreditCardCur.CreditCardNum)) {
				if(!MsgBox.ShowDefaultNo(this,MsgBoxButtons.YesNo,"This procedure is already linked with another credit card on this patient's "
					+"account. Adding the procedure to this card will result in the patient being charged twice for this procedure. Add this procedure?")) {
					return;
				}
				_hashSetAnswered.Add(CreditCardSaves.CodeProcedureOnOtherCard);
			}
			if(CreditCardCur.Procedures!="") {
				CreditCardCur.Procedures+=",";
			}
			CreditCardCur.Procedures+=procCode;
			FillProcs();
		}

		private void butRemoveProc_Click(object sender,EventArgs e) {
			if(listProcs.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a procedure first.");
				return;
			}
			List<string> listStrings=new List<string>(CreditCardCur.Procedures.Split(new char[] { ',' },StringSplitOptions.RemoveEmptyEntries));
			listStrings.RemoveAt(listProcs.SelectedIndex);
			CreditCardCur.Procedures=string.Join(",",listStrings);
			FillProcs();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(CreditCardCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Are you sure you want to delete this credit card?")) {
				return;
			}
			if(Reads_IsWhole) {
				DeleteThroughApi();
				return;
			}
			if(!Reads_LoadTokens()) {
				return;
			}
			long xWebResponseNum=0;
			bool hasDuplicatePaySimple=CreditCards.HasDuplicatePaySimpleToken(CreditCardCur);
			bool hasDuplicateXCharge=CreditCards.HasDuplicateXChargeToken(CreditCardCur);
			//Currently we don't send a delete request to Payconnect, but here if we need to do so in the future so this pattern isn't missed.
			bool hasDuplicatePayConnect=CreditCards.HasDuplicatePayConnectToken(CreditCardCur);
			#region X-Charge
			//Delete the archived X-Charge token 
			//Global Payments V2's card is deleted here only: its token means nothing to the others, and V2's own program (GpV2Client) has no call that deletes one.
			if(!hasDuplicateXCharge && !CreditCardCur.IsGlobalPaymentsV2() && ((_isEdgeExpressEnabled || _isXChargeEnabled) && CreditCardCur.XChargeToken!="")) {
				if(CreditCardCur.IsXWeb()) {
					try {
						xWebResponseNum=OpenPmsDentalBusiness.WebTypes.Shared.XWeb.XWebs.DeleteCreditCard(_patient.PatNum,CreditCardCur.CreditCardNum).XWebResponseNum;//Also deletes cc from db
					}
					catch(ODException ex) {
						//A refusal, or no clear answer from the card processor (CARD-DESK): the card stays on file.
						MessageBox.Show(ex.Message);
						return;
					}
				}
				else if(CreditCardCur.CCSource==CreditCardSource.EdgeExpressRCM || CreditCardCur.CCSource==CreditCardSource.EdgeExpressCNP || CreditCardCur.CCSource==CreditCardSource.EdgeExpressPaymentPortal) {
					Cursor=Cursors.WaitCursor;
					try {
						EdgeExpress.RcmResponse rcmResponse=EdgeExpress.RCM.DeleteAlias(_patient,Clinics.ClinicNum,CreditCardCur.XChargeToken,isWebPayment:false);
						Cursor=Cursors.Default;
						if(!rcmResponse.IsSuccess) {
							throw new ODException(Lans.g(this,"Error from EdgeExpress:")+" "+rcmResponse.RESULTMSG);
						}
					}
					catch(Exception ex) {
						try {
							XWebResponse xWebResponse=EdgeExpress.CNP.DeleteAlias(_patient.PatNum,CreditCardCur.XChargeToken);
							//Done only on an approval or alias success read from the answer (ResponseCode was never set here, so every answer passed; CARD-DESK).
							if(xWebResponse.XWebResponseCode==XWebResponseCodes.Approval || xWebResponse.XWebResponseCode==XWebResponseCodes.AliasSuccess) {
								ex.DoNothing();
							}
							else {
								throw new ODException(ex.Message,ex);
							}
						}
						catch(Exception exe) {
							Cursor=Cursors.Default;
							FriendlyException.Show(Lans.g(this,"There was a problem deleting the credit card.  Please try again."),exe);
							return;
						}
					}
				}
				else {
					if(!DeleteXChargeAlias()) {
						return;
					}
				}				
			}
			#endregion
			bool? isDeletedAtProcessor=DeleteAtProcessor(out bool isPaySimpleAsked);
			if(isDeletedAtProcessor!=null) {
				if(isDeletedAtProcessor.Value) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(!isPaySimpleAsked && !hasDuplicatePaySimple && !DeletePaySimpleToken()) {
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: with the order of the others and the log line
				if(LedgerL.TrySave(this,() => CreditCardSaves.Delete(CreditCardCur,xWebResponseNum))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			CreditCards.DeleteAndRefresh(CreditCardCur);
			DialogResult=DialogResult.OK;
		}
		
		///<summary>Deletes the card from X-Charge. Returns false when X-Charge refused or gave no clear answer: the card then stays here too. Where X-Charge is not set up any more, or not
		///on this computer, the user is told and the card can still be deleted here.</summary>
		private bool DeleteXChargeAlias() {
			Program program=Programs.GetCur(ProgramName.Xcharge);
			string path=Programs.GetProgramPath(program);
			if(program==null) {
				MsgBox.Show(this,"X-Charge entry is missing from the database.");//should never happen
				return true;
			}
			if(!program.Enabled) {
				if(Security.IsAuthorized(EnumPermType.Setup)) {
					using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
					formXchargeSetup.ShowDialog();
				}
				return true;
			}
			if(!File.Exists(path)) {
				MsgBox.Show(this,"Path is not valid.");
				if(Security.IsAuthorized(EnumPermType.Setup)) {
					using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
					formXchargeSetup.ShowDialog();
				}
				return true;
			}
			ProcessStartInfo processStartInfo=new ProcessStartInfo(path);
			processStartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
			string resultFile=PrefC.GetRandomTempFile("txt");
			try {
				File.Delete(resultFile);//delete the old result file.
			}
			catch {
				MsgBox.Show(this,"Could not delete XResult.txt file.  It may be in use by another program, flagged as read-only, or you might not have "
					+"sufficient permissions.");
				return true;
			}
			bool? isHeld=GetXChargeLogin(program,out string xUsername,out string xPassword,out string token);
			if(isHeld!=true) {
				return isHeld==false;//X-Charge doesn't hold it: nothing to delete there
			}
			processStartInfo.Arguments+="/TRANSACTIONTYPE:ARCHIVEVAULTDELETE ";
			processStartInfo.Arguments+="/XCACCOUNTID:"+token+" ";
			processStartInfo.Arguments+="/RESULTFILE:\""+resultFile+"\" ";
			processStartInfo.Arguments+="/USERID:"+xUsername+" ";
			processStartInfo.Arguments+="/PASSWORD:"+xPassword+" ";
			processStartInfo.Arguments+="/AUTOPROCESS ";
			processStartInfo.Arguments+="/AUTOCLOSE ";
			Cursor=Cursors.WaitCursor;
			Process process=new Process();
			process.StartInfo=processStartInfo;
			process.EnableRaisingEvents=true;
			process.Start();
			process.WaitForExit();
			Thread.Sleep(200);//Wait 2/10 second to give time for file to be created.
			Cursor=Cursors.Default;
			List<string> listLines;
			try {
				listLines=File.ReadAllLines(resultFile).ToList();
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				MsgBox.Show(this,"Could not read XResult.txt file.  It may be in use by another program, flagged as read-only, or you might not have "
					+"sufficient permissions.");
				return false;
			}
			if(!XChargeAnswer.IsAliasGone(listLines)) {
				MsgBox.Show(this,"There was a problem deleting this card within X-Charge.  Please try again.");
				return false;
			}
			return true;
		}

		///<summary>The API has PaySimple remove the card, then deletes it (READS-PAYMENTS P7). True: done. False: the card stays, and staff were told. Null: go on with the delete here. isPaySimpleAsked:
		///PaySimple gave no clear answer, and staff want the card deleted here all the same.</summary>
		private bool? DeleteAtProcessor(out bool isPaySimpleAsked) {
			isPaySimpleAsked=false;
			if(!LedgerCalls.IsOn() || !CreditCardSaves.CanDeleteAtProcessor(CreditCardCur)) {
				return null;
			}
			try {
				Cursor=Cursors.WaitCursor;
				CreditCardSaves.DeleteAtProcessor(CreditCardCur);
				return true;
			}
			catch(ApiException ex) when(ex.Code==CreditCardSaves.CodeByWorkstation) {
				return null;
			}
			catch(ApiException ex) when(ex.Code==CreditCardSaves.CodeProcessorUnclear) {
				Cursor=Cursors.Default;
				isPaySimpleAsked=IsDeletingAnyway(LedgerCalls.GetUserText(ex));
				return isPaySimpleAsked ? (bool?)null : false;
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,LedgerCalls.GetUserText(ex));
				return false;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}

		private bool IsDeletingAnyway(string reason) {
			return MessageBox.Show(Lans.g(this,"Error when deleting from PaySimple:")+"\r\n"+reason+"\r\n\r\n"
				+Lans.g(this,"Do you still want to delete the card from ")+PrefC.GetString(PrefName.SoftwareName)+"?",
				"",MessageBoxButtons.YesNo)!=DialogResult.No;
		}

		///<summary>Deletes the PaySimple token if there is one. Returns false if deleting the token failed.</summary>
		private bool DeletePaySimpleToken() {
			if(CreditCardCur.PaySimpleToken=="") {
				return true;
			}
			Cursor=Cursors.WaitCursor;
			try {
				if(CreditCardCur.IsPaySimpleACH()) {
					PaySimple.DeleteACHAccount(CreditCardCur);
				}
				else if(CreditCardCur.CCSource==CreditCardSource.PaySimple) {//Credit card
					PaySimple.DeleteCreditCard(CreditCardCur);
				}
			}
			catch(PaySimpleException ex) {
				MessageBox.Show(ex.Message);
				if(ex.ErrorType==PaySimpleError.CustomerDoesNotExist && MsgBox.Show(this,MsgBoxButtons.OKCancel,
					"Delete the link to the customer id for this patient?"))
				{
					PatientLinks.DeletePatNumTos(ex.CustomerId,PatientLinkType.PaySimple);
				}
				return false;
			}
			catch(Exception ex) {
				if(!IsDeletingAnyway(ex.Message)) {
					return false;
				}
			}
			finally {
				Cursor=Cursors.Default;
			}
			return true;
		}

		///<summary>Tells X-Charge the card's new expiration. False when X-Charge refused, gave no clear answer or is not set up: the card then stays as it was, and staff know.</summary>
		private bool ChangeXChargeAlias() {
			Program program=Programs.GetCur(ProgramName.Xcharge);
			string path=Programs.GetProgramPath(program);
			if(program==null){
				MsgBox.Show(this,"X-Charge entry is missing from the database.");//should never happen
				return false;
			}
			if(!program.Enabled){
				if(Security.IsAuthorized(EnumPermType.Setup)){
					using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
					formXchargeSetup.ShowDialog();
				}
				return false;
			}
			if(!File.Exists(path)){
				MsgBox.Show(this,"Path is not valid.");
				if(Security.IsAuthorized(EnumPermType.Setup)){
					using FormXchargeSetup formXchargeSetup=new FormXchargeSetup();
					formXchargeSetup.ShowDialog();
				}
				return false;
			}
			ProcessStartInfo processStartInfo=new ProcessStartInfo(path);
			processStartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
			string resultFile=PrefC.GetRandomTempFile("txt");
			try {
				File.Delete(resultFile);//delete the old result file.
			}
			catch {
				MsgBox.Show(this,"Could not delete XResult.txt file.  It may be in use by another program, flagged as read-only, or you might not have sufficient permissions.");
				return false;
			}
			bool? isHeld=GetXChargeLogin(program,out string xUsername,out string xPassword,out string token);
			if(isHeld!=true) {
				return isHeld==false;//X-Charge doesn't hold it: nothing to change there
			}
			//We can only change exp date for X-Charge via ARCHIVEAULTUPDATE.
			processStartInfo.Arguments+="/TRANSACTIONTYPE:ARCHIVEVAULTUPDATE ";
			processStartInfo.Arguments+="/XCACCOUNTID:"+token+" ";
			if(CreditCardCur.CCExpiration!=null && CreditCardCur.CCExpiration.Year>2005) {
				processStartInfo.Arguments+="/EXP:"+CreditCardCur.CCExpiration.ToString("MMyy")+" ";
			}
			processStartInfo.Arguments+="/RESULTFILE:\""+resultFile+"\" ";
			processStartInfo.Arguments+="/USERID:"+xUsername+" ";
			processStartInfo.Arguments+="/PASSWORD:"+xPassword+" ";
			processStartInfo.Arguments+="/AUTOPROCESS ";
			processStartInfo.Arguments+="/AUTOCLOSE ";
			Cursor=Cursors.WaitCursor;
			Process process=new Process();
			process.StartInfo=processStartInfo;
			process.EnableRaisingEvents=true;
			process.Start();
			process.WaitForExit();
			Thread.Sleep(200);//Wait 2/10 second to give time for file to be created.
			Cursor=Cursors.Default;
			string[] stringArrayLines=new string[0];
			try {
				stringArrayLines=File.ReadAllLines(resultFile);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ex.DoNothing();//no file, or it can't be read: no clear answer, as below
			}
			if(!stringArrayLines.Contains("RESULT=SUCCESS")) {
				MsgBox.Show(this,"There was a problem updating the credit card.  The card stays as it was.  Please try again.");
				return false;
			}
			return true;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!IsUpdatedFrequencyValid()) {
				return;
			}
			if(!VerifyData()) {
				return;
			}
			CreditCardCur.ExcludeProcSync=checkExcludeProcSync.Checked;
			CreditCardCur.Address=textAddress.Text;
			if(CardNumberMask.IsWholeNumber(textCardNumber.Text)) {//A whole card number is never stored (owner, 2026-12-12).
				textCardNumber.Text=CardNumberMask.Mask(textCardNumber.Text);
				MsgBox.Show(this,"Only the last four digits of the card number are saved.");
			}
			CreditCardCur.CCNumberMasked=textCardNumber.Text;
			CreditCardCur.PatNum=_patient.PatNum;
			CreditCardCur.Zip=textZip.Text;
			CreditCardCur.PaymentType=comboPaymentType.GetSelectedDefNum();
			CreditCardCur.CanChargeWhenNoBal=checkChrgWithNoBal.Checked;
			CreditCardCur.IsRecurringActive=checkIsRecurringActive.Checked;
			if(_isEdgeExpressEnabled || _isXChargeEnabled || _isPayConnectEnabled || _isPaySimpleEnabled || _isGlobalPaymentsV2Enabled) {//Only update recurring if using X-Charge, PayConnect, PaySimple, or Global Payments V1 or V2.
				CreditCardCur.ChargeAmt=PIn.Double(textChargeAmt.Text);
				CreditCardCur.DateStart=PIn.Date(textDateStart.Text);
				CreditCardCur.DateStop=PIn.Date(textDateStop.Text);
				CreditCardCur.Note=textNote.Text;
				if(comboPaymentPlans.SelectedIndex>0) {
					CreditCardCur.PayPlanNum=_listPayPlans[comboPaymentPlans.SelectedIndex-1].payPlanNum;
				}
				else {
					CreditCardCur.PayPlanNum=0;//Allows users to change from a recurring payplan charge to a normal one.
				}
				CreditCardCur.ChargeFrequency=GetFormattedChargeFrequency();
			}
			if(CreditCardCur.IsNew) {
				CreditCardCur.ItemOrder=SavedCardsRead==null ? CreditCards.GetItemOrderOfNew(_patient.PatNum) : SavedCardsRead.ListAll.Count;
				CreditCardCur.CCSource=CreditCardSource.None;
				CreditCardCur.ClinicNum=Clinics.ClinicNum;
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
					if(LedgerL.TrySave(this,() => CreditCardSaves.Create(CreditCardCur,null,_hashSetAnswered,LedgerL.Ask),x => DialogResult=DialogResult.OK)) {//the same one: the list shows it
						DialogResult=DialogResult.OK;
					}
					return;
				}
				CreditCards.Insert(CreditCardCur);
				SecurityLogs.MakeLogEntry(EnumPermType.CreditCardEdit,_patient.PatNum,"Credit Card Added");
			}
			else {
				#region EdgeExpress
				//Only the month and the year are told, so the processor is asked only when one of them changes (the day kept here differs by where the card came from). After a refusal nothing is saved here.
				bool isExpirationChanged=_creditCard.CCExpiration.Year!=CreditCardCur.CCExpiration.Year || _creditCard.CCExpiration.Month!=CreditCardCur.CCExpiration.Month;
				if(Reads_IsWhole) {//the card has no tokens here, so nobody is asked below
					bool? isSaved=isExpirationChanged ? ChangeAtCardCompany() : null;
					if(isSaved!=null) {
						if(isSaved.Value) {
							DialogResult=DialogResult.OK;
						}
						return;
					}
				}
				else if(!Reads_LoadTokens()) {
					return;
				}
				if(!Reads_IsWhole && _isEdgeExpressEnabled && CreditCardCur.XChargeToken!="" && !CreditCardCur.IsGlobalPaymentsV2() && isExpirationChanged)
				{
					Cursor=Cursors.WaitCursor;
					try {
						EdgeExpress.RcmResponse rcmResponse=EdgeExpress.RCM.UpdateAlias(_patient,Clinics.ClinicNum,CreditCardCur.XChargeToken,
							CreditCardCur.CCExpiration,isWebPayment:false);
						Cursor=Cursors.Default;
						if(!rcmResponse.IsSuccess) {
							throw new ODException(Lans.g(this,"Error from EdgeExpress:")+" "+rcmResponse.RESULTMSG);
						}
					}
					catch(Exception ex) {
						try {
							XWebResponse xWebResponse=EdgeExpress.CNP.UpdateAlias(_patient.PatNum,CreditCardCur.XChargeToken,CreditCardCur.CCExpiration);
							//Done only on an approval or alias success read from the answer (ResponseCode was never set here, so every answer passed; CARD-DESK).
							if(xWebResponse.XWebResponseCode==XWebResponseCodes.Approval || xWebResponse.XWebResponseCode==XWebResponseCodes.AliasSuccess) {
								//CNP was successful, don't throw error.
								ex.DoNothing();
							}
							else {
								throw new ODException(ex.Message,ex);
							}
						}
						catch(Exception exe) {
							Cursor=Cursors.Default;
							//The next charge would be refused if only the card here had the new expiration.
							FriendlyException.Show(Lans.g(this,"There was a problem updating the credit card.  The card stays as it was.  Please try again."),exe);
							return;
						}
					}
				}
				#endregion EdgeExpress
				#region X-Charge
				//Special logic for had a token and changed expiration date X-Charge
				else if(_isXChargeEnabled && CreditCardCur.XChargeToken!="" && !CreditCardCur.IsGlobalPaymentsV2() && isExpirationChanged)
				{ 
					if(!ChangeXChargeAlias()) {
						return;
					}
				}//End of special token logic
				#endregion
				#region PayConnect
				//Special logic for had a token and changed expiration date PayConnect
				//We have to compare the year and month of the expiration instead of just comparing expirations because the X-Charge logic stores the
				//expiration day of the month as the 1st in the db, but it makes more sense to set the expriation day of month to the last day in that month.
				//Since we only want to invalidate the PayConnect token if the expiration month or year is different, we will ignore any difference in day.
				if(_isPayConnectEnabled && CreditCardCur.PayConnectToken!=""
					&& (_creditCard.CCExpiration.Year!=CreditCardCur.CCExpiration.Year
						|| _creditCard.CCExpiration.Month!=CreditCardCur.CCExpiration.Month))
				{
					//if the expiration is changed, the token is no longer valid, so clear the token and token expiration so a new one can be
					//generated the next time a payment is processed using this card.
					CreditCardCur.PayConnectToken="";
					CreditCardCur.PayConnectTokenExp=DateTime.MinValue;
					//To match PaySimple, this should be enhanced to validate the cc number and get a new token.
				}
				#endregion
				#region PaySimple
				//Special logic for had a token and changed number or expiration date PaySimple
				//We have to compare the year and month of the expiration instead of just comparing expirations because the X-Charge logic stores the
				//expiration day of the month as the 1st in the db, but it makes more sense to set the expriation day of month to the last day in that month.
				//Since we only want to invalidate the PayConnect token if the expiration month or year is different, we will ignore any difference in day.
				if(_isPaySimpleEnabled && CreditCardCur.PaySimpleToken!=""
					&& (_creditCard.Zip!=CreditCardCur.Zip
						|| _creditCard.CCExpiration.Year!=CreditCardCur.CCExpiration.Year
						|| _creditCard.CCExpiration.Month!=CreditCardCur.CCExpiration.Month))
				{
					//TODO: Open form to have user enter the CC number.  Then make API call to update cc instead of wiping out token.
					//If the billing zip or the expiration changes, the token is invalid and they need to get a new one.
					CreditCardCur.PaySimpleToken="";
				}
				#endregion
				if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
					if(LedgerL.TrySave(this,() => {
						if(_isDuplicate) {
							CreditCardSaves.Create(CreditCardCur,_creditCard,_hashSetAnswered,LedgerL.Ask);
						}
						else {
							CreditCardSaves.Update(CreditCardCur,_creditCard,_hashSetAnswered,LedgerL.Ask);
						}
					},x => DialogResult=DialogResult.OK)) {
						DialogResult=DialogResult.OK;
					}
					return;
				}
				if(_isDuplicate) {
					CreditCards.Insert(CreditCardCur);
					SecurityLogs.MakeLogEntry(EnumPermType.CreditCardEdit,_patient.PatNum,"Credit Card Added");
				} 
				else {
					CreditCards.Update(CreditCardCur);
					CreditCards.InsertAuditTrailEntry(CreditCardCur,_creditCard);
				}
			}
			DialogResult=DialogResult.OK;
		}

	}
}