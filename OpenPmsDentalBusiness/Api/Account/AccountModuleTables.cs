// READS-RD6 (docs/port-notes/READS-RD6.md): the tables of the Account from the facts of getAccountModule. Each column has the text that AccountModules.GetAccount, GetPatientTable and GetPayPlans give it
// from the database; where the two differ on purpose, the port note says so. AccountModuleCompareTests compares the two column by column.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	///<summary>The names of everybody whom the rows of an answer name by number. Nothing is read for them: one who is gone has a blank name, as in the program.</summary>
	internal sealed class AccountPatientNames {
		private readonly Dictionary<long,Patient> _dictPatients;

		internal AccountPatientNames(IEnumerable<Patient> patientsFamily,IEnumerable<PatientNames> othersNames) {
			_dictPatients=patientsFamily.ToDictionary(x => x.PatNum);
			foreach(PatientNames names in othersNames) {
				_dictPatients.TryAdd(names.PatNum,new Patient { PatNum=names.PatNum,LName=names.LName,FName=names.FName,MiddleI=names.MiddleI,Preferred=names.Preferred });
			}
		}

		internal Patient Get(long patNum) {
			return _dictPatients.GetValueOrDefault(patNum)??new Patient { LName="",FName="",MiddleI="",Preferred="" };
		}
	}

	internal static class AccountModuleTables {
		///<summary>The table "account", in the order of the answer, which the balance follows. isWithBreakdown: what was paid on an adjustment is shown, as on a procedure. The notes are left out only for a statement.</summary>
		internal static DataTable MakeEntries(IReadOnlyList<AccountEntry> entries,AccountPatientNames accountPatientNames,bool isWithBreakdown,bool isWithPaymentNotes=true,
			bool isWithAdjustmentNotes=true)
		{
			DataTable table=AccountModules.MakeAccountTable();
			Dictionary<AccountEntryWords.EnumColor,string> dictColors=new Dictionary<AccountEntryWords.EnumColor,string>();
			string GetColor(AccountEntryWords.EnumColor enumColor) {
				if(!dictColors.TryGetValue(enumColor,out string? color)) {
					dictColors[enumColor]=color=AccountEntryWords.GetColorText(enumColor);
				}
				return color;
			}
			HashSet<long> hashSetProcNums=entries.Where(x => x.Procedure!=null).Select(x => x.Procedure!.ProcNum).ToHashSet();
			foreach(AccountEntry entry in entries) {
				DataRow dataRow=table.NewRow();
				SetCommon(dataRow,entry,accountPatientNames);
				switch(entry.Type) {
					case "Procedure":
						SetProcedure(dataRow,entry,Check(entry.Procedure),hashSetProcNums);
						break;
					case "Adjustment":
						AccountEntryAdjustment adjustment=Check(entry.Adjustment);
						bool isOfProcedure=entry.ProcNums!=null && entry.ProcNums.Count>0;
						dataRow["AdjNum"]=adjustment.AdjNum;
						SetAmounts(dataRow,isCharge:(entry.Credit??0)==0,isCredit:(entry.Credit??0)!=0,entry);
						dataRow["colorText"]=GetColor(AccountEntryWords.EnumColor.Adjustment);
						//What was paid on it is among the entries of its procedure, when it has one.
						dataRow["description"]=AccountEntryWords.GetAdjustment(adjustment,isWithPatPaid:isWithBreakdown && !isOfProcedure,isWithNote:isWithAdjustmentNotes);
						dataRow["ProcCode"]=Lans.g("AccountModule","Adjust");
						dataRow["procsOnObj"]=isOfProcedure ? Join(entry.ProcNums) : "0";
						break;
					case "Payment":
						AccountEntryPayment payment=Check(entry.Payment);
						SetAmounts(dataRow,isCharge:false,isCredit:true,entry);
						dataRow["colorText"]=GetColor(AccountEntryWords.EnumColor.Payment);
						dataRow["description"]=AccountEntryWords.GetPayment(payment,entry.Credit??0,
							payment.PatNum==entry.PatNum ? null : accountPatientNames.Get(payment.PatNum).GetNameFirstOrPreferredOrLast(),isWithNote:isWithPaymentNotes);
						dataRow["paymentsOnObj"]=payment.PayNum.ToString();
						dataRow["PayNum"]=payment.PayNum;
						dataRow["ProcCode"]=Lans.g("AccountModule",(payment.PayType??0)==0 ? "Txfr" : "Pay");
						dataRow["procsOnObj"]=Join(entry.ProcNums);
						dataRow["adjustsOnObj"]=Join(entry.AdjNums);
						break;
					case "Claim":
						AccountEntryClaim claim=Check(entry.Claim);
						dataRow["ClaimNum"]=claim.ClaimNum;
						dataRow["balance"]="";
						dataRow["colorText"]=GetColor(claim.ClaimStatus=="R" ? AccountEntryWords.EnumColor.ClaimReceived : AccountEntryWords.EnumColor.Claim);
						dataRow["description"]=AccountEntryWords.GetClaim(claim,GetCarrierName(claim.CarrierNum)??"");
						dataRow["ProcCode"]=Lans.g("AccountModule","Claim");
						dataRow["procsOnObj"]=Join(entry.ProcNums);
						break;
					case "InsPayment":
						AccountEntryInsPayment insPayment=Check(entry.InsPayment);
						SetAmounts(dataRow,isCharge:false,isCredit:true,entry);
						dataRow["ClaimNum"]=insPayment.ClaimNum;
						dataRow["ClaimPaymentNum"]="1";//a mark, as AccountModules has it
						dataRow["colorText"]=GetColor(AccountEntryWords.EnumColor.InsPayment);
						dataRow["description"]=AccountEntryWords.GetInsPayment(insPayment);
						dataRow["IsTransfer"]=insPayment.IsTransfer==true;
						dataRow["ProcCode"]=Lans.g("AccountModule","InsPay");
						break;
					case "PayPlan":
					case "PayPlanCharge":
					case "PayPlanCredit":
						SetPayPlan(dataRow,entry,Check(entry.PayPlan),accountPatientNames);
						dataRow["colorText"]=GetColor(AccountEntryWords.EnumColor.PayPlan);
						break;
					case "Statement":
						AccountEntryStatement statement=Check(entry.Statement);
						dataRow["balance"]="";
						dataRow["clinic"]="";
						dataRow["ClinicNum"]="0";
						dataRow["colorText"]=GetColor(AccountEntryWords.EnumColor.Statement);
						dataRow["description"]=AccountEntryWords.GetStatement(statement);
						dataRow["ProcCode"]=Lans.g("AccountModule","Stmt");
						dataRow["prov"]="";
						dataRow["StatementNum"]=statement.StatementNum;
						dataRow["SuperFamily"]=(statement.SuperFamily??0).ToString();
						break;
					default:
						throw MakeInvalid("an entry's Type");
				}
				table.Rows.Add(dataRow);
			}
			return table;
		}

		private static ApiException MakeInvalid(string what) {
			return Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,what);
		}

		private static T Check<T>(T? value) where T:class {
			return value??throw MakeInvalid("an entry");
		}

		private static string Join(List<long>? listNums) {
			return listNums==null ? "" : string.Join(",",listNums);
		}

		///<summary>Null when there is no carrier.</summary>
		private static string? GetCarrierName(long? carrierNum) {
			return (carrierNum??0)==0 ? null : Carriers.GetName(carrierNum!.Value);
		}

		///<summary>Every column as a row has it that says nothing there.</summary>
		private static void SetCommon(DataRow dataRow,AccountEntry entry,AccountPatientNames accountPatientNames) {
			DateTime date=ApiMaintenance.FromDate(entry.Date);
			dataRow["AbbrDesc"]="";
			dataRow["AdjNum"]=0;
			dataRow["balance"]=entry.Balance.ToString("n");
			dataRow["balanceDouble"]=entry.Balance;
			SetAmounts(dataRow,isCharge:false,isCredit:false,entry);
			dataRow["ClaimNum"]=0;
			dataRow["ClaimPaymentNum"]="0";
			dataRow["clinic"]=Clinics.GetDesc(entry.ClinicNum??0);
			dataRow["ClinicNum"]=entry.ClinicNum??0;
			dataRow["date"]=date.ToString(Lans.GetShortDateTimeFormat());
			dataRow["DateTime"]=date;
			dataRow["dateTimeSort"]=date;//the answer is in order
			dataRow["patient"]=accountPatientNames.Get(entry.PatNum).GetNameFirst();
			dataRow["PatNum"]=entry.PatNum;
			dataRow["PayNum"]=0;
			dataRow["PayPlanNum"]=0;
			dataRow["PayPlanChargeNum"]="0";
			dataRow["ProcNum"]="0";
			dataRow["ProcNumLab"]="";
			dataRow["procsOnObj"]="";
			dataRow["adjustsOnObj"]="";
			dataRow["prov"]=Providers.GetAbbr(entry.ProvNum??0);
			dataRow["signed"]="";
			dataRow["StatementNum"]=0;
			dataRow["ToothNum"]="";
			dataRow["ToothRange"]="";
			dataRow["tth"]="";
		}

		///<summary>isCharge and isCredit: that column shows a number, also 0.00.</summary>
		private static void SetAmounts(DataRow dataRow,bool isCharge,bool isCredit,AccountEntry entry) {
			decimal charge=isCharge ? entry.Charge??0 : 0;
			decimal credit=isCredit ? entry.Credit??0 : 0;
			dataRow["chargesDouble"]=charge;
			dataRow["charges"]=isCharge ? charge.ToString("n") : "";
			dataRow["creditsDouble"]=credit;
			dataRow["credits"]=isCredit ? credit.ToString("n") : "";
		}

		private static void SetProcedure(DataRow dataRow,AccountEntry entry,AccountEntryProcedure procedure,HashSet<long> hashSetProcNums) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			//A lab fee whose procedure is not in the list is a line of its own.
			bool isUnderProcedure=(procedure.ProcNumLab??0)!=0 && hashSetProcNums.Contains(procedure.ProcNumLab!.Value);
			SetAmounts(dataRow,isCharge:true,isCredit:false,entry);
			dataRow["AbbrDesc"]=procedureCode.AbbrDesc;
			dataRow["colorText"]=AccountEntryWords.GetColorTextProcedure(procedureCode.ProcCode);
			dataRow["description"]=(isUnderProcedure ? AccountEntryWords.LAB_FEE_MARK : "")+AccountEntryWords.GetProcedure(procedure);
			dataRow["InvoiceNum"]=(procedure.StatementNum??0)==0 ? "" : procedure.StatementNum!.Value.ToString();
			dataRow["ProcCode"]=procedureCode.ProcCode;
			dataRow["ProcNum"]=procedure.ProcNum.ToString();
			dataRow["ProcNumLab"]=(procedure.ProcNumLab??0).ToString();
			dataRow["signed"]=procedure.IsSigned==true ? "Signed" : "";
			dataRow["ToothNum"]=procedure.ToothNum??"";
			dataRow["ToothRange"]=procedure.ToothRange??"";
			dataRow["tth"]=Tooth.Display(procedure.ToothNum??"");
		}

		private static void SetPayPlan(DataRow dataRow,AccountEntry entry,AccountEntryPayPlan payPlan,AccountPatientNames accountPatientNames) {
			string? carrierName=GetCarrierName(payPlan.CarrierNum);
			bool isWhole=entry.Type=="PayPlan";
			bool isCharge=entry.Type=="PayPlanCharge";
			SetAmounts(dataRow,isCharge:isCharge,isCredit:!isCharge,entry);
			//The row stands on the guarantor's account and names the plan's patient.
			dataRow["patient"]=accountPatientNames.Get(payPlan.PatNum??entry.PatNum).GetNameFirst();
			dataRow["PayPlanNum"]=payPlan.PayPlanNum;
			if(isWhole) {
				dataRow["description"]=AccountEntryWords.GetPayPlan(carrierName);
				dataRow["ProcCode"]=Lans.g("AccountModule","PayPln");
				dataRow["prov"]="";
				return;
			}
			//A credit without a number of its own is one of a dynamic plan, for a procedure or an adjustment.
			bool isOfDynamicPlan=(payPlan.PayPlanChargeNum??0)==0;
			dataRow["description"]=AccountEntryWords.GetPayPlanCharge(payPlan.Note,carrierName);
			dataRow["PayPlanChargeNum"]=(payPlan.PayPlanChargeNum??0).ToString();
			dataRow["ProcCode"]=AccountEntryWords.GetPayPlanChargeKind(isCharge ? PayPlanChargeType.Debit : PayPlanChargeType.Credit);
			dataRow["procsOnObj"]=!isOfDynamicPlan && (entry.ProcNums==null || entry.ProcNums.Count==0) ? "0" : Join(entry.ProcNums);
			dataRow["adjustsOnObj"]=Join(entry.AdjNums);
		}

		///<summary>The table "patient": each member's balance, and the family's in the last row.</summary>
		internal static DataTable MakeBalances(Family family,List<AccountModuleBalancesItem> listBalances) {
			DataTable table=AccountModules.MakePatientTable();
			Dictionary<long,decimal> dictBalances=listBalances.ToDictionary(x => x.PatNum,x => x.Balance);
			foreach(Patient patient in family.ListPats) {
				if(!dictBalances.TryGetValue(patient.PatNum,out decimal balance)) {
					throw MakeInvalid("Balances");//a missing balance is not 0
				}
				AddBalance(table,balance,patient.GetNameLF(),patient.PatNum);
			}
			AddBalance(table,family.ListPats.Sum(x => dictBalances[x.PatNum]),Lans.g("AccountModule","Entire Family"),family.ListPats[0].PatNum);
			return table;
		}

		private static void AddBalance(DataTable table,decimal balance,string name,long patNum) {
			DataRow dataRow=table.NewRow();
			dataRow["balanceDouble"]=balance;
			dataRow["balance"]=balance.ToString("f");
			dataRow["name"]=name;
			dataRow["PatNum"]=patNum.ToString();
			table.Rows.Add(dataRow);
		}

		///<summary>The table "payplan".</summary>
		internal static DataTable MakePayPlans(IReadOnlyList<AccountPayPlan> payPlans,AccountPatientNames accountPatientNames) {
			DataTable table=AccountModules.MakePayPlanTable();
			foreach(AccountPayPlan payPlan in payPlans) {
				bool isInstallment=payPlan.Type=="Installment";
				DataRow dataRow=table.NewRow();
				string ToText(decimal? amount) {
					return isInstallment ? "" : (amount??0).ToString("n");
				}
				DateTime date=ApiMaintenance.FromDate(payPlan.Date);
				dataRow["accumDue"]=ToText(payPlan.AccumulatedDue);
				dataRow["balance"]=ToText(payPlan.Balance);
				dataRow["DateTime"]=date;
				dataRow["date"]=date.ToShortDateString();
				dataRow["dateTimeSort"]=date;
				dataRow["due"]=isInstallment ? (payPlan.Due??0).ToString("f") : ToText(payPlan.Due);
				dataRow["guarantor"]=isInstallment ? "" : accountPatientNames.Get(payPlan.Guarantor??0).GetNameLF();
				if(!isInstallment) {
					dataRow["Guarantor"]=payPlan.Guarantor??0;
					dataRow["PlanCategory"]=(payPlan.PlanCategory??0).ToString();
				}
				dataRow["InstallmentPlanNum"]=(payPlan.InstallmentPlanNum??0).ToString();
				dataRow["IsClosed"]=payPlan.IsClosed ? "1" : "0";
				dataRow["paid"]=ToText(payPlan.Paid);
				dataRow["patient"]=accountPatientNames.Get(payPlan.PatNum).GetNameLF();
				dataRow["PatNum"]=payPlan.PatNum;
				dataRow["PayPlanNum"]=payPlan.PayPlanNum??0;
				dataRow["principal"]=ToText(payPlan.Principal);
				dataRow["princPaid"]=ToText(payPlan.PrincipalPaid);
				dataRow["totalCost"]=ToText(payPlan.TotalCost);
				dataRow["type"]=payPlan.Type switch {
					"Dynamic" => "DPP",
					"Patient" => "PP",
					"Insurance" => "Ins",
					"Installment" => "IP",
					_ => throw MakeInvalid("a payment plan's Type"),
				};
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>The table "Commlog", the oldest first, as AccountModules.GetCommLog.</summary>
		internal static DataTable MakeCommLog(IReadOnlyList<AccountCommRow> rows,Family family) {
			DataTable table=AccountModules.MakeCommLogTable();
			Dictionary<long,string> dictFNames=family.ListPats.ToDictionary(x => x.PatNum,x => x.FName);
			List<Def> listDefsCommLogTypes=Defs.GetDefsForCategory(DefCat.CommLogTypes);
			foreach(AccountCommRow accountCommRow in rows) {
				DateTime dateTime=PracticeClock.FromApi(accountCommRow.DateTime);
				DataRow dataRow=table.NewRow();
				dataRow["CommDateTime"]=dateTime;
				dataRow["commDate"]=accountCommRow.Type=="Commlog" ? dateTime.ToString(Lans.GetShortDateTimeFormat()) : dateTime.ToShortDateString();
				dataRow["commTime"]=dateTime.TimeOfDay==TimeSpan.Zero ? "" : dateTime.ToString("h:mm")+dateTime.ToString("%t").ToLower();
				foreach(string name in new[] { "CommlogNum","EmailMessageNum","FormPatNum","SheetNum","EmailMessageHideIn","WebChatSessionNum" }) {
					dataRow[name]="0";
				}
				foreach(string name in new[] { "CommSource","commName","commType","colorText","mode" }) {
					dataRow[name]="";
				}
				dataRow["Note"]=accountCommRow.Note??"";
				dataRow["PatNum"]=accountCommRow.PatNum.ToString();
				dataRow["patName"]=dictFNames.GetValueOrDefault(accountCommRow.PatNum,"");
				string number=accountCommRow.Number.ToString();
				switch(accountCommRow.Type) {
					case "Commlog":
						dataRow["CommlogNum"]=number;
						dataRow["CommSource"]=((int)ParseEnum<CommItemSource>(accountCommRow.CommSource)).ToString();
						CommItemMode commItemMode=ParseEnum<CommItemMode>(accountCommRow.Mode);
						dataRow["mode"]=commItemMode==CommItemMode.None ? "" : Lans.g("enumCommItemMode",commItemMode.ToString());
						Def? def=listDefsCommLogTypes.FirstOrDefault(x => x.DefNum==accountCommRow.CommType);
						if(def!=null) {
							dataRow["commName"]=def.ItemName;
							dataRow["commType"]=def.ItemValue;
							dataRow["colorText"]=def.ItemColor.ToArgb()==Color.Empty.ToArgb() ? "" : def.ItemColor.ToArgb().ToString();
						}
						break;
					case "Email":
						dataRow["EmailMessageNum"]=number;
						dataRow["mode"]=Lans.g("enumCommItemMode",CommItemMode.Email.ToString());
						dataRow["EmailMessageHideIn"]=(accountCommRow.HideIn??new List<string>()).Aggregate(0,(sum,x) => sum | (int)ParseEnum<HideInFlags>(x)).ToString();
						if(accountCommRow.IsUnsent==true) {
							dataRow["Note"]="("+Lans.g("AccountModule","Unsent")+") "+dataRow["Note"];
						}
						break;
					case "Questionnaire":
						dataRow["FormPatNum"]=number;
						dataRow["commType"]=Lans.g("AccountModule","Questionnaire");
						dataRow["patName"]="";
						dataRow["PatNum"]="0";//as in the program, which shows it for every member of the family by its number
						break;
					case "Sheet":
						dataRow["SheetNum"]=number;
						dataRow["commType"]=Lans.g("AccountModule","Sheet");
						break;
					default:
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"CommLog.Type");
				}
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>The rows of the service date view, as RpServiceDateView.GetRows gives them: with the heading above what is attached to no procedure, which the answer has not. isDetailed: the estimate and the
		///patient's part stand on each procedure too.</summary>
		internal static List<ServiceDateViewRow> MakeServiceDateRows(IReadOnlyList<AccountModuleServiceDateViewItemsItem> items,AccountPatientNames accountPatientNames,bool isFamily,bool isDetailed) {
			List<ServiceDateViewRow> listRows=new List<ServiceDateViewRow>();
			bool isUnattachedBefore=false;
			foreach(AccountModuleServiceDateViewItemsItem item in items) {
				ServiceDateViewRow row=new ServiceDateViewRow { DateService=ApiMaintenance.FromDate(item.ServiceDate),Charge=item.Charge??0,Credit=item.Credit??0 };
				bool isUnattached=item.RowType=="Unattached";
				if(isUnattached && !isUnattachedBefore) {
					listRows.Add(new ServiceDateViewRow { RowKind=ServiceDateViewRowKind.UnallocatedHeading,TranType=ServiceDateViews.TYPE_UNALLOCATED,DateService=row.DateService,
						Reference=ServiceDateViews.REFERENCE_UNALLOCATED });
				}
				isUnattachedBefore=isUnattached;
				bool isTransaction=false;
				switch(item.RowType) {
					case "Procedure":
					case "Attached":
					case "Unattached":
						isTransaction=true;
						row.RowKind=ServiceDateViewRowKind.Transaction;
						row.TranType=GetTranType(item);
						row.Reference=(item.RowType=="Attached" ? "  " : "")+(item.Description??"");
						break;
					case "DayTotal":
						row.RowKind=ServiceDateViewRowKind.DayTotal;
						row.TranType=ServiceDateViews.TYPE_DAY_TOTAL;
						row.Reference=ServiceDateViews.REFERENCE_DAY_TOTAL;
						break;
					case "OverallTotal":
						row.RowKind=ServiceDateViewRowKind.OverallTotal;
						row.TranType=ServiceDateViews.TYPE_OVERALL_TOTAL;
						row.Reference=isFamily ? ServiceDateViews.REFERENCE_FAMILY_TOTAL : ServiceDateViews.REFERENCE_PATIENT_TOTAL;
						row.DateService=DateTime.MinValue;
						break;
					case "BalanceForward":
						row.RowKind=ServiceDateViewRowKind.BalanceForward;
						row.TranType=ServiceDateViews.TYPE_BALANCE_FORWARD;
						row.Reference=ServiceDateViews.REFERENCE_BALANCE_FORWARD;
						row.DateService=DateTime.MinValue;
						break;
					default:
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"ServiceDateView.RowType");
				}
				if(isTransaction) {
					row.TranNum=(item.Type=="WriteOff" ? "W" : "")+(item.PrimaryKey??0).ToString();
					row.DateTrans=row.IsProcedure ? DateTime.MinValue : ApiMaintenance.FromDate(item.TransDate);
					row.PatNum=item.PatNum??0;
					row.PatientName=accountPatientNames.Get(row.PatNum).FName;
					row.ProcNum=item.ProcNum??0;
					row.ProvNum=item.ProvNum??0;
					row.ProvAbbr=Providers.GetAbbr(row.ProvNum);
					row.ClinicNum=item.ClinicNum??0;
					row.ParentNum=item.ParentNum??0;
					row.CodeNum=item.CodeNum??0;
					row.ProcCode=ProcedureCodes.GetFirstOrDefault(x => x.CodeNum==row.CodeNum)?.ProcCode??"";
					row.ToothNum=item.ToothNum??"";
					row.ToothRange=item.ToothRange??"";
					row.Surf=item.Surf??"";
				}
				if(!isTransaction || row.IsProcedure) {
					row.InsBal=item.InsBal??0;
					row.AcctBal=item.AcctBal??0;
					row.Balance=row.InsBal+row.AcctBal;//before what insurance is expected to pay
					row.ShowsBalance=true;
					row.ShowsInsAndAcctBal=!isTransaction || isDetailed;
				}
				listRows.Add(row);
			}
			return listRows;
		}

		///<summary>By the texts of ServiceDateViewCoreRow.TranType. The credit of a dynamic payment plan is an ordinary one here: both are opened by their plan.</summary>
		private static string GetTranType(AccountModuleServiceDateViewItemsItem item) {
			if(item.RowType=="Procedure") {
				return ServiceDateViews.TYPE_PROC;
			}
			bool isAttached=item.RowType=="Attached";
			switch(item.Type) {
				case "Adjustment":
					return isAttached ? "Adj-Att." : "Adj";
				case "PaySplit":
					return (isAttached ? "PatPay Att." : "PatPay")+((item.PayPlanNum??0)==0 ? "" : " PayPlan");
				case "InsPayment":
					return isAttached ? "InsPay-Att." : "InsPay";
				case "WriteOff":
					return isAttached ? "WriteOff-Att." : "WriteOff";
				case "PayPlanCharge":
					return isAttached ? "PayPlan Charge Att." : "PayPlan Charge";
				case "PayPlanCredit":
					return "PayPlan Credit";
				default:
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"ServiceDateView.Type");
			}
		}

		///<summary>A name that is not there is the first value. One that this program does not know is an invalid answer, not another value.</summary>
		private static T ParseEnum<T>(string? name) where T:struct,Enum {
			if(name==null) {
				return default;
			}
			return Enum.TryParse(name,out T value) ? value : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,typeof(T).Name);
		}

		///<summary>The table "misc", as AccountModules.GetMisc names its rows. The amounts due of payment plans are for statements only.</summary>
		internal static DataTable MakeMisc(string famFinancial,decimal balanceForward,decimal patInsEst,decimal unearned) {
			DataTable table=new DataTable("misc");
			table.Columns.Add("descript");
			table.Columns.Add("value");
			table.Rows.Add("FamFinancial",famFinancial);
			foreach(string name in new[] { "patientPayPlanDue","dynamicPayPlanDue","payPlanDue" }) {
				table.Rows.Add(name,POut.Decimal(0));
			}
			table.Rows.Add("balanceForward",POut.Decimal(balanceForward));
			table.Rows.Add("patInsEst",POut.Decimal(patInsEst));
			table.Rows.Add("unearnedIncome",POut.Decimal(unearned));
			return table;
		}
	}
}
