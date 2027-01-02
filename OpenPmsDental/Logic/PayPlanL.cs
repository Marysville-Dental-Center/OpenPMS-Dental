using System.Collections.Generic;
using System.Linq;
using System.Windows;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using System;
using CodeBase;
using OpenPmsDental.UI;
using System.Data;
using System.Text;
using System.Drawing;
using IncomeTransferMade=OpenPmsDentalBusiness.Api.IncomeTransferMade;

namespace OpenPmsDental {
	/// <summary>Provides a central location for both PayPlan and PayPlanDynamic to use the same, or similar methods.</summary>
	public class PayPlanL {
		///<summary>READS-PAYMENTS: the plan for its window. False: the OpenPMS API gave no answer, and that was said. In a build that reads through the API the window reads the plan itself, so that
		///only its kind is needed, which the account's table has.</summary>
		///<param name="tablePayPlans">The table "payplan" of the account. Null, or without the plan: it is asked for.</param>
		///<param name="payPlan">Null: it was deleted.</param>
		public static bool TryGetToOpen(System.Windows.Forms.Form owner,long payPlanNum,DataTable tablePayPlans,out PayPlan payPlan) {
			payPlan=null;
			if(!LedgerL.IsReadThroughApi) {
				payPlan=PayPlans.GetOne(payPlanNum);
				return true;
			}
			DataRow dataRow=tablePayPlans?.Select().FirstOrDefault(x => PIn.Long(x["PayPlanNum"].ToString())==payPlanNum);
			if(dataRow!=null) {
				payPlan=new PayPlan { PayPlanNum=payPlanNum,PatNum=PIn.Long(dataRow["PatNum"].ToString()),IsDynamic=dataRow["type"].ToString()=="DPP" };
				return true;
			}
			PayPlan payPlanStored=null;
			bool isRead=ApiListWindow.TryRead(owner,() => payPlanStored=OpenPmsDentalBusiness.Api.Rows.ApiRows.Get<PayPlan>(payPlanNum));
			payPlan=payPlanStored;
			return isRead;
		}

		///<summary>Sorts by the first column, as a date column, in ascending order.</summary>
		public static int ComparePayPlanRows(GridRow x,GridRow y) {
			DateTime dateTimeX=DateTime.Parse(x.Cells[0].Text);
			DateTime dateTimeY=DateTime.Parse(y.Cells[0].Text);
			if(dateTimeX<dateTimeY) {
				return -1;
			}
			else if(dateTimeX>dateTimeY) {
				return 1;
			}
			//dateTimeX==dateTimeY
			//We want to put recalculated charges to the bottom of the current date.  This is a "final" point when recalculating and needs to be at the end.
			if(x.Cells[2].Text.Trim().ToLower().Contains("recalculated based on") && !y.Cells[2].Text.Trim().ToLower().Contains("recalculated based on")) {
				return 1;
			}
			if(!x.Cells[2].Text.Trim().ToLower().Contains("recalculated based on") && y.Cells[2].Text.Trim().ToLower().Contains("recalculated based on")) {
				return -1;
			}
			//If there is more than one recalculate charge, sort by descending charge amount. This only matters if one of the recalculated charges is 0
			if(x.Cells[2].Text.Trim().ToLower().Contains("recalculated based on") && y.Cells[2].Text.Trim().ToLower().Contains("recalculated based on")) {
				if(PIn.Double(x.Cells[3].Text)<PIn.Double(y.Cells[3].Text)) {
					return 1;
				}
				return -1;
			}
			//Show charges before Payment on the same date.
			if(x.Tag.GetType()==typeof(PayPlanCharge)) {//x is charge (Type.Equals doesn't seem to work in sorters for some reason)
				if(y.Tag.GetType()==typeof(PaySplit) || y.Tag.GetType()==typeof(DataRow)) {//y is credit, x goes first
					return -1;
				}
				else {//x and y are both charges (Not likely, they shouldn't have same dates) unless they are adjustments
					if(string.IsNullOrEmpty(x.Cells[7].Text) && !string.IsNullOrEmpty(y.Cells[7].Text)) {
						return -1;
					}
					else if(!string.IsNullOrEmpty(x.Cells[7].Text) && string.IsNullOrEmpty(y.Cells[7].Text)) {
						return 1;
					}
				}
			}
			else {//x is credit
				if(y.Tag.GetType()==typeof(PayPlanCharge)) {//y is charge
					return 1;
				}
				//x and y are both Payments
			}
			return x.Cells[2].Text.CompareTo(y.Cells[2].Text);//Sort by description.  This orders the payment plan charges which are on the same date by 
			//their charge number.  Might order payments by check number as well.
		}

		public static int CompareMergedPayPlanRows(GridRow x,GridRow y) {
			DateTime dateTimeX=DateTime.Parse(x.Cells[0].Text);
			DateTime dateTimeY=DateTime.Parse(y.Cells[0].Text);
			DynamicPayPlanRowData dynamicPayPlanRowDataX=(DynamicPayPlanRowData)x.Tag;
			DynamicPayPlanRowData dynamicPayPlanRowDataY=(DynamicPayPlanRowData)y.Tag;
			if(dateTimeX<dateTimeY) {
				return -1;
			}
			else if(dateTimeX>dateTimeY) {
				return 1;
			}
			//Show charges before Payment on the same date.
			if(dynamicPayPlanRowDataX.IsChargeRow()) {//x is charge (Type.Equals doesn't seem to work in sorters for some reason)
				if(dynamicPayPlanRowDataY.IsPaymentRow()) {//y is credit, x goes first
					return -1;
				}
			}
			else {//x is credit
				if(dynamicPayPlanRowDataY.IsChargeRow()) {//y is charge
					return 1;
				}
				//x and y are both Payments
			}
			return 0;
		}

		#region How the plan stands
		///<summary>PLAN-RECKON (docs/specs/payment-plans-reckoning.md): two more columns, after the others. payPlanStandingShown: null adds none.</summary>
		public static void AddStandingColumns(GridOD gridOD,PayPlanStandingShown payPlanStandingShown) {
			if(payPlanStandingShown==null) {
				return;
			}
			gridOD.Columns.Add(new GridColumn(Lan.g("PayPlanAmortization","Paid"),60,System.Windows.Forms.HorizontalAlignment.Right));
			gridOD.Columns.Add(new GridColumn(Lan.g("PayPlanAmortization","Left"),60,System.Windows.Forms.HorizontalAlignment.Right));
		}

		///<summary>The two cells of each row, in the order in which the rows are shown. isStoredOnly: the charges to come are the window's own, for terms that are not saved.</summary>
		public static void SetStanding(List<GridRow> listGridRows,PayPlanStandingShown payPlanStandingShown,bool isStoredOnly) {
			if(payPlanStandingShown==null) {
				return;
			}
			List<PayPlanLineShown> listLines=listGridRows.ConvertAll(x => {
				List<PayPlanCharge> listPayPlanCharges=x.Tag is DynamicPayPlanRowData rowData ? rowData.ListPayPlanCharges : x.Tag is PayPlanCharge payPlanCharge ? new List<PayPlanCharge> { payPlanCharge } : new List<PayPlanCharge>();
				return new PayPlanLineShown { Date=listPayPlanCharges.Count==0 ? (DateTime?)null : listPayPlanCharges[0].ChargeDate.Date,
					ListPayPlanChargeNums=listPayPlanCharges.Select(y => y.PayPlanChargeNum).Where(y => y!=0).ToList() };
			});
			Dictionary<int,(decimal paid,decimal left)> dictLines=PayPlanStandingWords.GetOfLines(payPlanStandingShown.ListInstallments.Where(x => !isStoredOnly || x.ListPayPlanChargeNums.Count>0),listLines);
			for(int i=0;i<listGridRows.Count;i++) {
				bool isNamed=dictLines.TryGetValue(i,out (decimal paid,decimal left) line);
				listGridRows[i].Cells.Add(isNamed ? line.paid.ToString("n") : "");
				listGridRows[i].Cells.Add(isNamed ? line.left.ToString("n") : "");
			}
		}

		///<summary>Under the last line that is due, or the first one: overdue since, paid ahead, money for another one. Before the grid's EndUpdate.</summary>
		public static void SetStandingNote(GridOD gridOD,PayPlanStandingShown payPlanStandingShown,int indexLastDue,string textToMove) {
			if(payPlanStandingShown==null || gridOD.ListGridRows.Count==0) {
				return;
			}
			gridOD.NoteSpanStart=1;
			gridOD.NoteSpanStop=gridOD.Columns.Count-1;
			gridOD.ListGridRows[Math.Max(indexLastDue,0)].Note=string.Join("\r\n",new[] { PayPlanStandingWords.GetOverdue(payPlanStandingShown.DateOverdueSince),
				PayPlanStandingWords.GetPaidAhead(payPlanStandingShown.PaidAhead,payPlanStandingShown.ListInstallments),textToMove }.Where(x => x!=""));
		}

		///<summary>The line about money for another provider or clinic, and the button that moves it, which is there only then.</summary>
		public static string FillMove(OpenPmsDental.UI.Button butMove,PayPlanStandingShown payPlanStandingShown,List<PaySplit> listPaySplits) {
			butMove.Visible=payPlanStandingShown?.ToMove>0;
			if(!butMove.Visible) {
				return "";
			}
			(string from,string to)=PayPlanStandingWords.GetWhose(payPlanStandingShown,listPaySplits.Where(x => x.SplitAmt>0).Select(x => (x.ProvNum,x.ClinicNum)),x => Providers.GetAbbr(x),x => Clinics.GetAbbr(x));
			butMove.Text=PayPlanStandingWords.GetButtonMove(to);
			if(System.Windows.Forms.TextRenderer.MeasureText(butMove.Text,butMove.Font).Width>butMove.Width-8) {
				butMove.Text=PayPlanStandingWords.GetButtonMove("");//the line names them
			}
			return PayPlanStandingWords.GetToMove(payPlanStandingShown.ToMove,from,to);
		}

		///<summary>Moves the plan's money to whose it is, after a preview. Dated today. patNum: who pays the plan. True when it was moved.</summary>
		public static bool TryMoveMoney(System.Windows.Forms.Form formOwner,long patNum,long payPlanNum) {
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,DateTime.Today)) {
				return false;
			}
			IncomeTransferMade incomeTransferMade=null;
			if(!LedgerL.TrySave(formOwner,() => incomeTransferMade=PaymentSaves.PreviewPlanMove(patNum,payPlanNum,Clinics.ClinicNum))) {
				return false;
			}
			if(incomeTransferMade.Splits.Count==0) {
				MsgBox.Show(formOwner,"There is nothing to move any more.");
				return true;//the window reads the plan again
			}
			List<string> listLines=incomeTransferMade.Splits.GroupBy(x => (x.ProvNum??0,x.ClinicNum??0)).Select(x => (name:Providers.GetAbbr(x.Key.Item1)+(PrefC.HasClinicsEnabled ? ", "+Clinics.GetAbbr(x.Key.Item2) : ""),
				amount:x.Sum(y => y.SplitAmt))).Where(x => x.amount!=0).OrderBy(x => x.amount).Select(x => x.name+": "+x.amount.ToString("c")).ToList();
			if(MessageBox.Show(formOwner,Lan.g("PayPlanStanding","This is entered today, as an income transfer:")+"\r\n"+string.Join("\r\n",listLines)+"\r\n\r\n"
				+Lan.g("PayPlanStanding","What the patient owes stays the same. Move it?"),"",System.Windows.Forms.MessageBoxButtons.YesNo)!=System.Windows.Forms.DialogResult.Yes)
			{
				return false;
			}
			return LedgerL.TrySave(formOwner,() => PaymentSaves.MakePlanMove(formOwner,patNum,payPlanNum,Clinics.ClinicNum,incomeTransferMade.Basis));
		}

		///<summary>For whom a split on the plan is entered: who pays the plan. With version 4 of the plans' setting, and without a plan, it stays who it is.</summary>
		public static long GetPayer(PayPlan payPlan,long patNum) {
			return payPlan==null || payPlan.Guarantor==0 || PrefC.GetInt(PrefName.PayPlansVersion)==(int)PayPlanVersions.NoCharges ? patNum : payPlan.Guarantor;
		}

		///<summary>One question for all plans on which a payment puts more than they have charged. True for a plan: it is paid down; false: kept for its next payments. False: back to the payment.</summary>
		public static bool TryAskAbove(System.Windows.Forms.Form formOwner,List<PayPlanStandingShown> listAbove,Func<long,DateTime> funcGetDate,out Dictionary<long,bool> dictAnswers) {
			dictAnswers=new Dictionary<long,bool>();
			string keep=Lan.g("PayPlanStanding",PayPlanStandingWords.AnswerKeep);
			string payDown=Lan.g("PayPlanStanding",PayPlanStandingWords.AnswerPayDown);
			if(listAbove.Count==1) {
				System.Windows.Forms.DialogResult dialogResult=UiMessageBox.ShowLabels(formOwner,PayPlanStandingWords.GetAbove(listAbove[0].AboveCharged),"",System.Windows.Forms.MessageBoxButtons.YesNoCancel,
					new[] { keep,payDown,Lan.g("PayPlanStanding",PayPlanStandingWords.AnswerBack) },System.Windows.Forms.MessageBoxIcon.None,System.Windows.Forms.MessageBoxDefaultButton.Button3);
				if(dialogResult==System.Windows.Forms.DialogResult.Cancel) {
					return false;
				}
				dictAnswers[listAbove[0].PayPlanNum]=dialogResult==System.Windows.Forms.DialogResult.No;
				return true;
			}
			List<InputBoxParam> listInputBoxParams=listAbove.ConvertAll(x => new InputBoxParam { InputBoxType_=InputBoxType.ComboSelect,LabelText=PayPlanStandingWords.GetAboveOfOne(x.AboveCharged,funcGetDate(x.PayPlanNum)),
				ListSelections=new List<string> { keep,payDown } });
			while(true) {
				InputBox inputBox=new InputBox(listInputBoxParams);
				inputBox.SetTitle(Lan.g("PayPlanStanding","The patient pays more than the plans have charged"));
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel) {
					return false;
				}
				List<int> listIndices=inputBox.ListControls.OfType<WpfControls.UI.ComboBox>().Select(x => x.SelectedIndex).ToList();
				for(int i=0;i<listAbove.Count;i++) {
					listInputBoxParams[i].SelectedIndex=listIndices[i];
				}
				if(listIndices.Contains(-1)) {
					MsgBox.Show("PayPlanStanding","Please choose for each plan.");
					continue;
				}
				for(int i=0;i<listAbove.Count;i++) {
					dictAnswers[listAbove[i].PayPlanNum]=listIndices[i]==1;
				}
				return true;
			}
		}
		#endregion How the plan stands

		public static GridRow CreateRowForPayPlanCharge(PayPlanCharge payPlanCharge,int payPlanChargeOrdinal,bool isDynamic=false,PayPlanFacts payPlanFacts=null) {
			string descript="#"+payPlanChargeOrdinal;
			if(isDynamic && payPlanCharge.LinkType==PayPlanLinkType.Procedure) {
				Procedure procedure=payPlanFacts==null ? Procedures.GetOneProc(payPlanCharge.FKey,false) : payPlanFacts.GetProcedure(payPlanCharge.FKey);
				if(procedure!=null) {
					if(payPlanCharge.ChargeDate==DateTime.MaxValue && (procedure.ProcStatus==ProcStat.TP || procedure.ProcStatus==ProcStat.TPi)) {
						descript="";
					}
					ProcedureCode procCode=payPlanFacts==null ? ProcedureCodes.GetProcCodeFromDb(procedure.CodeNum) : ProcedureCodes.GetProcCode(procedure.CodeNum);
					if(procCode!=null) {
						descript+=" "+procCode.ProcCode;
					}
					if(procCode.AbbrDesc!="") {
						descript+=" - "+procCode.AbbrDesc;
					}
				}
			}
			if(isDynamic && payPlanCharge.LinkType==PayPlanLinkType.Adjustment) {
				descript+=" - "+Lan.g("Payment Plan","Adjustment");
			}
			if(payPlanCharge.Note!="") {
				descript+=" "+payPlanCharge.Note;
				//Don't add a # if it's a recalculated charge because they aren't "true" payplan charges.
				if(payPlanCharge.Note.Trim().ToLower().Contains("recalculated based on")) {
					descript=payPlanCharge.Note;
				}
			}
			GridRow row=new GridRow();//Charge row
			row.Cells.Add(payPlanCharge.ChargeDate.ToShortDateString());//0 Date
			row.Cells.Add(Providers.GetAbbr(payPlanCharge.ProvNum));//1 Prov Abbr
			row.Cells.Add(descript);//2 Descript
			if(payPlanCharge.Principal<0 && payPlanCharge.IsOffset) {//Offsetting Debits
				row.Cells.Add((payPlanCharge.Principal).ToStringNetFx("n"));//principal
				row.Cells.Add("");//interest
				row.Cells.Add("");//due
				row.Cells.Add("");//payment
			}
			else if(PayPlanEdit.IsAdjustment(payPlanCharge)) {
				row.Cells.Add("");//principal
				row.Cells.Add("");//interest
				row.Cells.Add("");//due
				row.Cells.Add("");//payment
				if(!isDynamic) {
					row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Adjustment").ItemColor;
					row.Cells.Add((payPlanCharge.Principal).ToStringNetFx("n")); //adjustment
				}
			}
			else {//regular charge
				row.Cells.Add((payPlanCharge.Principal).ToStringNetFx("n"));//3 Principal
				row.Cells.Add(payPlanCharge.Interest.ToStringNetFx("n"));//4 Interest
				row.Cells.Add((payPlanCharge.Principal+payPlanCharge.Interest).ToStringNetFx("n"));//5 Due
				row.Cells.Add("");//6 Payment
				if(!isDynamic) {//Dynamic payment plans do not have pay plan adjustments.
					row.Cells.Add("");//7 Adjustment
				}
			}
			row.Cells.Add("");//8 Balance (filled later)
			if(isDynamic && payPlanCharge.PayPlanChargeNum==0) {
				row.ColorText=System.Drawing.Color.Gray;//it isn't an actual charge yet, it hasn't come due and been inserted into the database. 
			}
			row.Tag=payPlanCharge;
			return row;
		}

		public static GridRow CreateRowForPatientPayPlanSplit(DataRow dataRowBundlePayment,PaySplit paySplit) {
			string descript=Defs.GetName(DefCat.PaymentTypes,PIn.Long(dataRowBundlePayment["PayType"].ToString()));
			if(dataRowBundlePayment["CheckNum"].ToString()!="") {
				descript+=" #"+dataRowBundlePayment["CheckNum"].ToString();
			}
			descript+=" "+paySplit.SplitAmt.ToStringNetFx("c");
			if(PIn.Double(dataRowBundlePayment["PayAmt"].ToString())!=paySplit.SplitAmt) {
				descript+=Lans.g("PayPlanL","(split)");
			}
			GridRow row=new GridRow();
			row.Cells.Add(paySplit.DatePay.ToShortDateString());//0 Date
			row.Cells.Add(Providers.GetAbbr(PIn.Long(dataRowBundlePayment["ProvNum"].ToString())));//1 Prov Abbr
			row.Cells.Add(descript);//2 Descript
			row.Cells.Add("");//3 Principal
			row.Cells.Add("");//4 Interest
			row.Cells.Add("");//5 Due
			row.Cells.Add(paySplit.SplitAmt.ToStringNetFx("n"));//6 Payment
			row.Cells.Add("");//7 Adjustment - Does not exist for dynamic payment plans
			row.Cells.Add("");//8 Balance (filled later)
			row.Tag=paySplit;
			row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Payment").ItemColor;
			return row;
		}

		public static GridRow CreateRowForClaimProcs(DataRow dataRowBundleClaimProc,bool isDynamic=false) {
			//Either a claimpayment or a bundle of claimprocs with no claimpayment that were on the same date.
			string descript=Defs.GetName(DefCat.InsurancePaymentType,PIn.Long(dataRowBundleClaimProc["PayType"].ToString()));
			if(dataRowBundleClaimProc["CheckNum"].ToString()!="") {
				descript+=" #"+dataRowBundleClaimProc["CheckNum"];
			}
			if(PIn.Long(dataRowBundleClaimProc["ClaimPaymentNum"].ToString())==0) {
				descript+="No Finalized Payment";
			}
			else {
				double checkAmt=PIn.Double(dataRowBundleClaimProc["CheckAmt"].ToString());
				descript+=" "+checkAmt.ToStringNetFx("c");
				double insPayAmt=PIn.Double(dataRowBundleClaimProc["InsPayAmt"].ToString());
				if(OpenPmsDentalBusiness.Api.AccountArea.AccountEntryWords.IsSplit((decimal)checkAmt,(decimal)insPayAmt)) {
					descript+=" "+Lans.g("PayPlanL","(split)");
				}
			}
			GridRow row=new GridRow();
			row.Cells.Add(PIn.DateT(dataRowBundleClaimProc["DateCP"].ToString()).ToShortDateString());//0 Date
			row.Cells.Add(Providers.GetLName(PIn.Long(dataRowBundleClaimProc["ProvNum"].ToString())));//1 Prov Abbr
			row.Cells.Add(descript);//2 Descript
			row.Cells.Add("");//3 Principal
			row.Cells.Add("");//4 Interest
			row.Cells.Add("");//5 Due
			row.Cells.Add(PIn.Double(dataRowBundleClaimProc["InsPayAmt"].ToString()).ToStringNetFx("n"));//6 Payment
			if(!isDynamic) {
				row.Cells.Add("");//7 Adjustment
			}
			row.Cells.Add("");//8 Balance (filled later)
			row.Tag=dataRowBundleClaimProc;
			row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Insurance Payment").ItemColor;
			return row;
		}

		///<summary>Changes to the database are all made when the form is closed, so securitylog entries have been consolidated into this method.
		///Centralized so both Dynamic and Static payment plans can use the same method.</summary>
		///<param name="downPaymentChargesOld">25.2: sum of the plan's down payment charges when they were last logged (PayPlanAudits.SumDownPaymentCharges).
		///Only old-style plans can change their down payment charges; dynamic plans pass 0 for both.</param>
		public static void MakeSecLogEntries(PayPlan payPlan,PayPlan payPlanOld,bool hasSignatureChanged,bool isSigOldValid,bool isSigBlank,
			bool isSigValid, bool isPrinting=false,double downPaymentChargesOld=0,double downPaymentChargesNew=0)
		{
			//logs creating, closing out, deleting, and signing of payment plan.
			//deleted logs are in butDelete_click since that method doesn't call SaveData.
			if(isPrinting) {// Don't make log entry if the print button was clicked.
				return;
			}
			string planType="Patient ";
			if(payPlan.IsDynamic) {
				planType="";
			}
			//new
			if(payPlanOld.IsNew) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan created.",payPlanOld.PayPlanNum,DateTime.MinValue);
				return;
			}
			//closed
			if(!payPlan.IsClosed && payPlanOld.IsClosed) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan reopened.",payPlanOld.PayPlanNum,DateTime.MinValue);
			}
			if(hasSignatureChanged) {
				//signed
				if(!isSigOldValid && !isSigBlank && isSigValid) {
					SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
								(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan signed.",payPlanOld.PayPlanNum,DateTime.MinValue);
				}
				//sig invalidated
				if(isSigOldValid && (!isSigValid || isSigBlank)) {
					SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
								(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan signature invalidated.",payPlanOld.PayPlanNum,DateTime.MinValue);
				}
			}
			//guarantor changed
			if(payPlanOld.Guarantor != payPlan.Guarantor) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan guarantor changed from "
							+RecordReferenceText.Of(RecordKind.Patient,payPlanOld.Guarantor)+" to "+RecordReferenceText.Of(RecordKind.Patient,payPlan.Guarantor)+".",payPlanOld.PayPlanNum,DateTime.MinValue);
			}
			//Completed Amt Changed. 25.1: the entry gives the old and new amounts. Dynamic plans are logged where the amount is recalculated
			//(PayPlanEdit.SaveDynamicPaymentPlanAndTerms), so they are not logged twice.
			if(!payPlan.IsDynamic) {
				string textCompletedAmt=PayPlanAudits.GetCompletedAmtChangeText(payPlanOld.CompletedAmt,payPlan.CompletedAmt);
				if(textCompletedAmt!="") {
					SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
								(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan "+textCompletedAmt,payPlanOld.PayPlanNum,DateTime.MinValue);
				}
			}
			//Down Payment Changed (25.2): the terms' down payment, else the down payment charges.
			PayPlanAudits.LogDownPaymentChange(payPlan,payPlanOld.DownPayment,payPlan.DownPayment,downPaymentChargesOld,downPaymentChargesNew);
			//Ins Plan Changed
			if(payPlanOld.PlanNum != payPlan.PlanNum) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan ins plan changed.",payPlanOld.PayPlanNum,DateTime.MinValue);
			}
			//Note Changed
			if(payPlanOld.Note != payPlan.Note) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan note changed.",payPlanOld.PayPlanNum,DateTime.MinValue);
			}
			//closed
			if(payPlan.IsClosed && !payPlanOld.IsClosed) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanEdit,payPlan.PatNum,
							(payPlan.PlanNum == 0 ? planType : "Insurance ") + "Payment Plan closed.",payPlanOld.PayPlanNum,DateTime.MinValue);
			}
		}

		///<summary>25.1/25.2: after MakeSecLogEntries logged a save (not a print), the logged amounts become the new starting point, so saving again in
		///the same window (Print or Sign and Print, then OK) does not log the same completed amount or down payment change twice.</summary>
		public static void AdvanceAuditBaseline(PayPlan payPlan,PayPlan payPlanOld,bool isPrinting) {
			if(isPrinting || payPlanOld.IsNew) {
				return;
			}
			payPlanOld.CompletedAmt=payPlan.CompletedAmt;
			payPlanOld.DownPayment=payPlan.DownPayment;
		}

		/// <summary>Creates a list of GridRows where PayPlanCharges are merged into 1 row with the same date, and PaySplits with the same PayNum. Returns the list with 1 Row for 1 date set of charges, and 1 Row for 1 Set of paysplits grouped by PayNum. listPayPlanCharges needs to be sorted by ChargeDate in ascending order.</summary>
		public static List<GridRow> CreateRowsForDynamicPayPlanCharges(List<PayPlanCharge> listPayPlanCharges,DataTable tableBundledPayments,bool ungrouped,PayPlanFacts payPlanFacts=null) {
			List<GridRow> listGridRowsMerged=new List<GridRow>();//List of grid rows that get returned at the end.
			List<PaySplit> listPaySplits=payPlanFacts==null ? PaySplits.GetFromBundled(tableBundledPayments) : payPlanFacts.ListPaySplits;
			if(ungrouped) {//Charge rows ungrouped.
				int numCharges=0;
				DateTime datePrevCharge=DateTime.MinValue;
				List<long> listProcNums=listPayPlanCharges.Where(x => x.LinkType==PayPlanLinkType.Procedure).Select(x => x.FKey).ToList();
				List<Procedure> listProcedures=payPlanFacts==null ? Procedures.GetManyProc(listProcNums,false) : payPlanFacts.GetProcedures(listProcNums);
				List<long> listCodeNums=listProcedures.Select(x => x.CodeNum).ToList();
				List<ProcedureCode> listProcedureCodes=ProcedureCodes.GetCodesForCodeNums(listCodeNums);
				for(int i=0;i<listPayPlanCharges.Count;i++) {
					if(listPayPlanCharges[i].ChargeDate!=datePrevCharge) {
						numCharges++;
					}
					string descript="#"+numCharges;
					if(listPayPlanCharges[i].LinkType==PayPlanLinkType.Procedure) {
						Procedure procedure=listProcedures.FirstOrDefault(x => x.ProcNum==listPayPlanCharges[i].FKey);
						if(procedure!=null) {
							if(listPayPlanCharges[i].ChargeDate==DateTime.MaxValue && (procedure.ProcStatus==ProcStat.TP || procedure.ProcStatus==ProcStat.TPi)) {
								descript="";
							}
							ProcedureCode procedureCode=listProcedureCodes.FirstOrDefault(x=> x.CodeNum==procedure.CodeNum);
							if(procedureCode!=null) {
								descript+=" "+procedureCode.ProcCode;
							}
							if(procedureCode.AbbrDesc!="") {
								descript+=" - "+procedureCode.AbbrDesc;
							}
						}
					}
					//I think this if statement can be removed.
					if(listPayPlanCharges[i].LinkType==PayPlanLinkType.Adjustment) {
						descript+=" - "+Lan.g("Payment Plan","Adjustment");
					}
					if(listPayPlanCharges[i].Note!="") {
						descript+=" "+listPayPlanCharges[i].Note;
					}
					GridRow row=new GridRow();
					row.Cells.Add(listPayPlanCharges[i].ChargeDate.ToShortDateString());
					row.Cells.Add(descript);
					row.Cells.Add(listPayPlanCharges[i].Principal.ToStringNetFx("n"));
					row.Cells.Add(listPayPlanCharges[i].Interest.ToStringNetFx("n"));
					row.Cells.Add((listPayPlanCharges[i].Principal+listPayPlanCharges[i].Interest).ToStringNetFx("n"));
					row.Cells.Add("");
					row.Cells.Add("");
					if(listPayPlanCharges[i].ChargeDate>DateTime.Today) {
						row.ColorText=System.Drawing.Color.Gray;//Future charges can be in the DB if they were edited(so PayPlanChargeNum isn't always 0)
					}
					row.Tag=new DynamicPayPlanRowData() {
						ListPayPlanCharges=new List<PayPlanCharge>(){listPayPlanCharges[i]},
						IsDownPayment=listPayPlanCharges[i].IsDownPayment//25.1 flag (A-PAY)
					};
					listGridRowsMerged.Add(row);
					datePrevCharge=listPayPlanCharges[i].ChargeDate;
				}
				for(int i=0;i<listPaySplits.Count;i++) {
					string descript=Defs.GetName(DefCat.PaymentTypes,PIn.Long(tableBundledPayments.Rows[i]["PayType"].ToString()));
					if(tableBundledPayments.Rows[i]["CheckNum"].ToString()!="") {
						descript+=" #"+tableBundledPayments.Rows[i]["CheckNum"].ToString();
					}
					descript+=" "+listPaySplits[i].SplitAmt.ToStringNetFx("c");
					if(PIn.Double(tableBundledPayments.Rows[i]["PayAmt"].ToString())!=listPaySplits[i].SplitAmt) {
						descript+=Lans.g("PayPlanL","(split)");
					}
					GridRow row=new GridRow();
					row.Cells.Add(listPaySplits[i].DatePay.ToShortDateString());//1 Date
					row.Cells.Add(descript);//2 Description
					row.Cells.Add("");//3 Principal
					row.Cells.Add("");//4 Interest
					row.Cells.Add("");//5 Due
					row.Cells.Add(listPaySplits[i].SplitAmt.ToStringNetFx("n"));//6 Payment
					row.Cells.Add("");//7 Balance (filled later)
					row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Payment").ItemColor;
					row.Tag=new DynamicPayPlanRowData() {
						PayNum=listPaySplits[i].PayNum
					};
					listGridRowsMerged.Add(row);
				}
				listGridRowsMerged.Sort(PayPlanL.CompareMergedPayPlanRows);
				return listGridRowsMerged;
			}
			//Charge rows grouped by ChargeDate.
			List<DateTime> listDateTimesCharges=listPayPlanCharges.Select(x => x.ChargeDate).OrderBy(x=>x).Distinct().ToList();
			for(int i=0;i<listDateTimesCharges.Count;i++) {
				List<PayPlanCharge> listPayPlanChargesForDate=listPayPlanCharges.FindAll(x=>x.ChargeDate==listDateTimesCharges[i]);
				double principal=listPayPlanChargesForDate.Sum(x=>x.Principal);
				double interest=listPayPlanChargesForDate.Sum(x=>x.Interest);
				double due=principal+interest;
				string descript="#"+(i+1);
				bool isDownPayment=listPayPlanChargesForDate.Any(x=>x.IsDownPayment);//25.1 flag (A-PAY)
				if(isDownPayment) {
					descript+=" Down Payment";
				}
				GridRow row=new GridRow();
				row.Cells.Add(listDateTimesCharges[i].ToShortDateString());
				row.Cells.Add(descript);
				row.Cells.Add(principal.ToStringNetFx("n"));
				row.Cells.Add(interest.ToStringNetFx("n"));
				row.Cells.Add(due.ToStringNetFx("n"));
				row.Cells.Add("");
				row.Cells.Add("");//6 Balance (filled later)
				if(listPayPlanChargesForDate.Any(x => x.ChargeDate>DateTime.Today)) {
					row.ColorText=System.Drawing.Color.Gray;//Future charges can be in the DB if they were edited(so PayPlanChargeNum isn't always 0)
				}
				row.Tag=new DynamicPayPlanRowData() {
					ListPayPlanCharges=listPayPlanChargesForDate,
					IsDownPayment=isDownPayment
				};
				listGridRowsMerged.Add(row);
			}
			List<long> listPayNums=listPaySplits.Select(x=>x.PayNum).Distinct().ToList(); 
			for(int i=0;i<listPayNums.Count;i++) {
				List<PaySplit> listPaySplitsForPayment=listPaySplits.FindAll(x=>x.PayNum==listPayNums[i]);
				string datePay=listPaySplitsForPayment[0].DatePay.ToShortDateString();
				double sumSplitAmt=listPaySplitsForPayment.Sum(x=>x.SplitAmt);
				GridRow row=new GridRow();
				row.Cells.Add(datePay);//0 Date
				row.Cells.Add("Payment");//1 Description
				row.Cells.Add("");//2 Principal
				row.Cells.Add("");//3 Interest
				row.Cells.Add("");//4 Due
				row.Cells.Add(sumSplitAmt.ToStringNetFx("n"));//5 Payment
				row.Cells.Add("");//6 Balance (filled later)
				row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Payment").ItemColor;
				row.Tag=new DynamicPayPlanRowData() {
					PayNum=listPayNums[i]
				};
				listGridRowsMerged.Add(row);
			}
			listGridRowsMerged.Sort(PayPlanL.CompareMergedPayPlanRows);
			return listGridRowsMerged;
		}

		///<summary>Creates all of the rows for the Production Tab. It will also create the rows when the "Show Attahed P&I" checkbox is checked.</summary>
		public static List<GridRow> CreateGridRowsForProductionTab(DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData,bool showAttachedProductionAndIncome) {
			List<PayPlanCharge> listPayPlanCharges=ListTools.DeepCopy<PayPlanCharge,PayPlanCharge>(dynamicPaymentPlanModuleData.ListPayPlanChargesExpected).OrderBy(x=>x.ChargeDate).ToList();
			List<string> listDescriptions=new List<string>();
			int numCharges=0;
			DateTime datePrevCharge=DateTime.MinValue;
			for(int i=0;i<listPayPlanCharges.Count;i++) {// Creates descriptions for charge rows
				if(listPayPlanCharges[i].ChargeDate!=datePrevCharge) {
					numCharges++;
				}
				string descript="#"+numCharges+": Charge";
				if(listPayPlanCharges[i].IsDownPayment) {//25.1 flag (A-PAY)
					descript+=" Down Payment";
				}
				listDescriptions.Add(descript);
				datePrevCharge=listPayPlanCharges[i].ChargeDate;
			}
			listPayPlanCharges.Reverse();//Reversing the order so that we can remove elements from the list once they are found down below. 
			listDescriptions.Reverse();
			List<GridRow> listGridRows=new List<GridRow>();
			List<PaySplit> listPaySplits=dynamicPaymentPlanModuleData.Facts==null ? PaySplits.GetFromBundled(PaySplits.GetForPayPlan(dynamicPaymentPlanModuleData.PayPlan.PayPlanNum))
				: dynamicPaymentPlanModuleData.Facts.ListPaySplits.ToList();
			listPaySplits.Reverse();//Same reason why we are reversing listPayPlanCharges.
			for(int i=0;i<dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Count;i++) {
				GridRow row=new GridRow();
				DateTime dateShowing=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].CreditDate;
				if(PrefC.GetBool(PrefName.PayPlanItemDateShowProc)){
					dateShowing=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].ProductionDate;
				}
				if(dateShowing==DateTime.MinValue) {//credit was just added 
					row.Cells.Add(DateTime.Today.ToShortDateString());//Date Showing
				}
				else {
					row.Cells.Add(dateShowing.ToShortDateString());//Date Showing
				}
				row.Cells.Add(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].ProductionDate.ToShortDateString());//Date Production
				row.Cells.Add(Providers.GetAbbr(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].ProvNum));//Provider
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(Clinics.GetAbbr(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].ClinicNum));//Clinic
				}
				row.Cells.Add(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].Description);//Description
				row.Cells.Add(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].AmountOriginal.ToString("f"));//Amount
				if(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].AmountOverride==0) {
					row.Cells.Add("");//if no override was entered cell should be blank. Override
				}
				else {
					row.Cells.Add(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].AmountOverride.ToString("f"));//Override
				}
				row.Tag=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i];
				listGridRows.Add(row);
				if(!showAttachedProductionAndIncome) {
					continue;
				}
				for(int j=listPayPlanCharges.Count-1;j>=0;j--) {//This is why we are reversing the order of listPayPlanCharges. 
					if(listPayPlanCharges[j].LinkType!=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].LinkType || 
						listPayPlanCharges[j].FKey!=dynamicPaymentPlanModuleData.ListPayPlanProductionEntries[i].PriKey) {
						continue;
					}
					row=new GridRow();
					row.Cells.Add("");//Date Added
					row.Cells.Add(listPayPlanCharges[j].ChargeDate.ToShortDateString());//Date
					row.Cells.Add("");//Provider
					if(PrefC.HasClinicsEnabled) {
						row.Cells.Add("");//Clinic
					}
					row.Cells.Add(listDescriptions[j]);//Description
					row.Cells.Add((listPayPlanCharges[j].Principal+listPayPlanCharges[j].Interest).ToStringNetFx("n"));//Amount
					//This field cant be edited here
					GridCell gridCell=new GridCell("N/A");//Amount Override
					gridCell.ColorText=Color.Gray;
					row.Cells.Add(gridCell);
					row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"PayPlan").ItemColor;//There isn't an ItemName for "Charge". Using "PayPlan" instead.
					row.Tag=new DynamicPayPlanRowData() {
						ListPayPlanCharges=listPayPlanCharges
					};
					listGridRows.Add(row);
					for(int k=listPaySplits.Count-1;k>=0;k--) {//This is why we are reversing the order of listPaySplits.
						if(listPayPlanCharges[j].PayPlanChargeNum==0) {
							break;//Future payment plan charges will never have payments associated with them.
						}
						if(listPaySplits[k].PayPlanChargeNum!=listPayPlanCharges[j].PayPlanChargeNum) {
							continue;
						}
						string descript="Payment";
						if(listPaySplits[k].PayPlanDebitType!=PayPlanDebitTypes.Unknown) {//Not a legacy split or a current prepayment.
							descript+=" ("+listPaySplits[k].PayPlanDebitType+")";
						}
						row=new GridRow();
						row.Cells.Add("");//Date Added
						row.Cells.Add(listPaySplits[k].DatePay.ToShortDateString());//Date
						row.Cells.Add("");//Provider
						if(PrefC.HasClinicsEnabled) {
							row.Cells.Add("");//Clinic
						}
						row.Cells.Add(descript);//Description
						row.Cells.Add(listPaySplits[k].SplitAmt.ToStringNetFx("n"));//Amount
						//This field cant be edited here
						gridCell=new GridCell("N/A");//Amount Override
						gridCell.ColorText=Color.Gray;
						row.Cells.Add(gridCell);
						row.ColorText=Defs.GetDefByExactName(DefCat.AccountColors,"Payment").ItemColor;
						row.Tag=new DynamicPayPlanRowData() {
							PayNum=listPaySplits[k].PayNum
						};
						listGridRows.Add(row);
						listPaySplits.RemoveAt(k);
					}
					listPayPlanCharges.RemoveAt(j);
					listDescriptions.RemoveAt(j);
				}
			}
			return listGridRows;
		}
	}

	public class DynamicPayPlanRowData {
		public List<long> ListPayPlanChargeNums { get => ListPayPlanCharges.Select(x=>x.PayPlanChargeNum).ToList(); }
		public long PayNum=0;
		public bool IsDownPayment=false;
		public List<PayPlanCharge> ListPayPlanCharges=new List<PayPlanCharge>();

		public bool IsChargeRow() {
			return ListPayPlanCharges.Count>0;
		}
		public bool IsPaymentRow() {
			return PayNum!=0;
		}
	}

}
