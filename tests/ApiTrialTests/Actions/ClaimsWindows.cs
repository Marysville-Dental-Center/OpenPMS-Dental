// What the actions of the claims area share: patients with coverage and work done, their claims, the windows as staff open them, and the sums that must agree by themselves after each action that
// moves money (docs/specs/claims-move-program.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	internal static class ClaimsWindows {
		public const string FILLING="D2392";
		public const string CROWN="D2740";
		public const string CARRIER="Example Dental Plan";
		public const int DAYS_AGO=10;
		///<summary>In Keys: a check that the action made and took back.</summary>
		public const string GIVEN_UP="given_up";
		///<summary>In Keys: an estimate that the action made and took back.</summary>
		public const string GIVEN_UP_ROW="given_up_row";

		#region Rows
		///<summary>A patient with a plan that pays half, and a filling of 200.00 and a crown of 1200.00 done ten days ago, estimated and not billed.</summary>
		public static void ArrangeWork(TrialContext trialContext) {
			ArrangeWork(trialContext,ProcStat.C);
		}

		public static void ArrangeWork(TrialContext trialContext,ProcStat procStat) {
			SetSender(isProgram:false);//an action before may have changed it
			ClaimsNextInsurance.FuncAskProgram=ClaimsApiQuestionL.Ask;//as ProgramEntry does; without it nobody is asked about the next insurance's claims
			Patient patient=NewOpenedPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["filling"]=NewWork(patient,FILLING,"3",200,procStat);
			trialContext.Keys["crown"]=NewWork(patient,CROWN,"14",1200,procStat);
			Cover(trialContext,CARRIER,"",50);
		}

		///<summary>A patient whose account was opened before. The program makes the rows of the notes and of EHR when it first shows a patient, and with Patients on the API it does not; that is of no claim.</summary>
		public static Patient NewOpenedPatient() {
			Patient patient=Rows.NewPatient();
			PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			EhrPatients.Refresh(patient.PatNum);
			return patient;
		}

		///<summary>The OpenPMS API keeps the claims, always. isProgram: the setting Legacy Open Dental claims is on, so that the program sends them.</summary>
		public static void SetSender(bool isProgram) {
			if(isProgram) {//the computers of the start run, and none said its version: with an older program among them the API closes the area
				DataCore.NonQ("UPDATE computer SET LastHeartBeat='0001-01-01' WHERE LastHeartBeat>'0001-01-01'");
			}
			DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES ('"+ClaimsLegacySetting.KEY_LEGACY+"','"+(isProgram ? "1" : "0")+"'),('"+ClaimsLegacySetting.KEY_SENDING_ONLY+"','"
				+(isProgram ? "1" : "0")+"') ON DUPLICATE KEY UPDATE SettingValue=VALUES(SettingValue)");//never deleted: two people's action arranges it twice
			ForkSettings.GetTableFromCache(true);
		}

		///<summary>With a second plan that pays 30 percent after the first.</summary>
		public static void ArrangeWorkOfTwoPlans(TrialContext trialContext) {
			ArrangeWork(trialContext);
			Cover(trialContext,CARRIER+" East","second_",30,2);
		}

		public static long NewWork(Patient patient,string code,string tooth,double fee,ProcStat procStat=ProcStat.C,int daysAgo=DAYS_AGO) {
			return ProcedureT.CreateProcedure(patient,code,procStat,tooth,fee,DateTime.Today.AddDays(-daysAgo),provNum:patient.PriProv,clinicNum:Rows.CLINIC,surf:code==FILLING ? "MO" : "").ProcNum;
		}

		///<summary>prefix: of the names in Keys (plan, inssub, patplan, carrier).</summary>
		public static void Cover(TrialContext trialContext,string carrierName,string prefix,int percent,int ordinal=1,string planType="",bool isMedical=false) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,carrierName,planType,ordinal:ordinal,isMedical:isMedical,subscriberID:"1234");
			long planNum=insuranceInfo.ListInsPlans[0].PlanNum;
			foreach(string code in new[] { FILLING,CROWN }) {//by code: the categories of the start have no codes
				BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(code),percent);
			}
			BenefitT.CreateAnnualMax(planNum,BenefitCoverageLevel.Individual,1500);
			trialContext.Keys[prefix+"plan"]=planNum;
			trialContext.Keys[prefix+"inssub"]=insuranceInfo.ListInsSubs[0].InsSubNum;
			trialContext.Keys[prefix+"patplan"]=insuranceInfo.ListPatPlans[0].PatPlanNum;
			trialContext.Keys[prefix+"carrier"]=insuranceInfo.ListCarriers[0].CarrierNum;
			DataCore.NonQ("UPDATE carrier SET Address='1 Example Plaza',City='Salem',State='OR',Zip='97301',Phone='(503)555-0190',ElectID='EX001' WHERE CarrierNum="+POut.Long(insuranceInfo.ListCarriers[0].CarrierNum));
			Carriers.RefreshCache();
			Estimate(patient.PatNum);
		}

		///<summary>The estimates of all procedures, as after any save of insurance.</summary>
		public static void Estimate(long patNum) {
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patNum));
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patNum);
			foreach(Procedure procedure in Procedures.Refresh(patNum).OrderBy(x => x.ProcNum)) {
				//as when it was planned and then completed: old work that is entered as completed gets no estimate
				Procedure procedurePlanned=procedure.Copy();
				procedurePlanned.ProcStatus=ProcStat.TP;
				Procedures.ComputeEstimates(procedurePlanned,patNum,ref listClaimProcs,true,listInsPlans,listPatPlans,listBenefits,null,null,true,Patients.GetPat(patNum).Age,listInsSubs);
				Procedures.ComputeEstimates(procedure,patNum,ref listClaimProcs,false,listInsPlans,listPatPlans,listBenefits,null,null,true,Patients.GetPat(patNum).Age,listInsSubs);
			}
		}

		///<summary>The claims of the two procedures as the account makes them: the first one waits to be sent, that of a second plan is held.</summary>
		public static void ArrangeClaim(TrialContext trialContext) {
			ArrangeWork(trialContext);
			NewClaims(trialContext);
		}

		public static void ArrangeClaimsOfTwoPlans(TrialContext trialContext) {
			ArrangeWorkOfTwoPlans(trialContext);
			NewClaims(trialContext);
		}

		///<summary>Sent, on that day.</summary>
		public static void ArrangeSent(TrialContext trialContext) {
			ArrangeSent(trialContext,5);
		}

		public static void ArrangeSent(TrialContext trialContext,int daysAgo) {
			ArrangeClaim(trialContext);
			SetSent(trialContext.Keys["claim"],daysAgo);
		}

		public static void SetSent(long claimNum,int daysAgo) {
			Claim claim=Claims.GetClaim(claimNum);
			claim.ClaimStatus="S";
			claim.DateSent=DateTime.Today.AddDays(-daysAgo);
			claim.DateSentOrig=claim.DateSent;
			Claims.Update(claim);
		}

		///<summary>The claim was paid 100.00 for the filling and 500.00 for the crown; the check of insurance is not entered yet.</summary>
		public static void ArrangePaid(TrialContext trialContext) {
			ArrangeSent(trialContext);
			SetPaid(trialContext.Keys["claim"],100,500);
		}

		public static void SetPaid(long claimNum,params double[] arrayAmounts) {
			List<ClaimProc> listClaimProcs=GetRows(claimNum);
			for(int i=0;i<listClaimProcs.Count;i++) {
				listClaimProcs[i].Status=ClaimProcStatus.Received;
				listClaimProcs[i].InsPayAmt=arrayAmounts[i];
				listClaimProcs[i].DateCP=DateTime.Today;
				listClaimProcs[i].DateEntry=DateTime.Today;
				ClaimProcs.Update(listClaimProcs[i]);
			}
			Claim claim=Claims.GetClaim(claimNum);
			claim.ClaimStatus="R";
			claim.DateReceived=DateTime.Today;
			claim.InsPayAmt=arrayAmounts.Sum();
			Claims.Update(claim);
		}

		///<summary>The check for it, too.</summary>
		public static void ArrangeCheck(TrialContext trialContext) {
			ArrangePaid(trialContext);
			trialContext.Keys["check"]=NewCheck(600,trialContext.Keys["claim"]);
		}

		public static long NewCheck(double amount,params long[] arrayClaims) {
			return NewCheck(amount,false,arrayClaims);
		}

		public static long NewCheck(double amount,bool isPartial,params long[] arrayClaims) {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=amount,CheckNum="1001",CarrierName=CARRIER,ClinicNum=Rows.CLINIC,IsPartial=isPartial,
				PayType=Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true)[0].DefNum };
			ClaimPayments.Insert(claimPayment);
			for(int i=0;i<arrayClaims.Length;i++) {
				ClaimProcs.AttachToPayment(arrayClaims[i],claimPayment.ClaimPaymentNum,claimPayment.CheckDate,i+1);
			}
			return claimPayment.ClaimPaymentNum;
		}

		///<summary>Keys: claim, and second_claim when there is a second plan.</summary>
		public static void NewClaims(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			List<CreateClaimItem> listCreateClaimItems=Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.C).Select(x => new CreateClaimItem { ProcNum=x.ProcNum,ChargesDouble=x.ProcFee })
				.ToList();
			CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(Patients.GetPat(patNum),Patients.GetFamily(patNum),listCreateClaimItems,false);
			if(!createClaimDataWrapper.HasError) {
				createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(false,createClaimDataWrapper);
			}
			List<Claim> listClaims=Claims.Refresh(patNum).OrderBy(x => x.ClaimNum).ToList();
			if(createClaimDataWrapper.HasError || listClaims.Count==0) {
				throw new InvalidOperationException("No claim was made: "+createClaimDataWrapper.ErrorMessage);
			}
			trialContext.Keys["claim"]=listClaims[0].ClaimNum;
			if(listClaims.Count>1) {
				trialContext.Keys["second_claim"]=listClaims[1].ClaimNum;
			}
		}

		///<summary>The rows of the claim, the filling first.</summary>
		public static List<ClaimProc> GetRows(long claimNum) {
			return ClaimProcs.RefreshForClaim(claimNum).OrderBy(x => x.ProcNum).ThenBy(x => x.ClaimProcNum).ToList();
		}

		///<summary>Settings that the action stands on. They stay for the actions after it, so each action names its own.</summary>
		public static void SetPrefs(params (PrefName,string)[] arrayPrefs) {
			RoutedConnection.Arrange(() => {//also in the middle of an action it isn't the action's: no save of a setting, which the audit trail would have
				foreach((PrefName prefName,string value) in arrayPrefs) {
					Prefs.UpdateRaw(prefName.ToString(),value);
				}
			});
			Prefs.RefreshCache();
		}
		#endregion Rows

		#region Changed back
		///<summary>What an action of the area changes or deletes.</summary>
		private static readonly (string Table,string Where)[] _arrayRows=new[] { ("claim","PatNum={patient}"),("claimproc","PatNum={patient}"),("claimpayment","ClaimPaymentNum={check}"),
			("claimtracking","ClaimNum={claim}"),("claimattach","ClaimNum={claim}"),("etrans","PatNum={patient}"),("etrans835attach","ClaimNum={claim}"),
			("etrans","EtransNum={era}"),("etransmessagetext","EtransMessageTextNum={era_text}"),("etrans835","EtransNum={era}"),("etrans835attach","EtransNum={era}"),
			("etrans","EtransNum={second_era}"),("etransmessagetext","EtransMessageTextNum={second_era_text}"),("etrans835","EtransNum={second_era}"),("etrans835attach","EtransNum={second_era}") };
		///<summary>Tables whose rows say to the second when they were changed: Arrange may write them on one side a second later than on the other, and PutBack would keep that apart.</summary>
		private static readonly string[] _arrayTablesOfPatient=new[] { "claim","claimproc" };

		///<summary>The action with ChangeBack: its rows as Arrange left them, to the second. The rights to change and delete are asked for the row's own date, or only when a value changes: who may
		///not do it has to be refused for that, and not because the row is gone or has the values already.</summary>
		public static TrialAction WithChangeBack(TrialAction trialAction) {
			if(trialAction.Permission==EnumPermType.None || trialAction.KindsOf!="" || trialAction.ChangeBack!=null) {
				return trialAction;
			}
			return new TrialAction(trialAction.Name,x => {
				trialAction.Arrange(x);
				Keep(x);
			},trialAction.Act) { User=trialAction.User,Permission=trialAction.Permission,PermissionBefore=trialAction.PermissionBefore,OpenToAnybody=trialAction.OpenToAnybody,DaysAgo=trialAction.DaysAgo,Read=trialAction.Read,Between=trialAction.Between,ChangesNothing=trialAction.ChangesNothing,
				ChangeBack=PutBack };
		}

		private static void Keep(TrialContext trialContext) {
			if(trialContext.Keys.TryGetValue("patient",out long patNum)) {
				foreach(string table in _arrayTablesOfPatient) {
					DataCore.NonQ("UPDATE "+table+" SET SecDateTEdit=CURDATE() WHERE PatNum="+POut.Long(patNum));
				}
			}
			List<(string Delete,string Insert)> listCommands=new List<(string Delete,string Insert)>();
			foreach((string table,string whereKeys) in _arrayRows) {
				string where=trialContext.Keys.Aggregate(whereKeys,(x,key) => x.Replace("{"+key.Key+"}",POut.Long(key.Value)));
				if(where.Contains('{')) {
					continue;//the action has none
				}
				string[] arrayColumns=DataCore.GetTable("SHOW COLUMNS FROM "+table).Rows.Cast<DataRow>().Select(x => "`"+x["Field"]+"`").ToArray();
				string values=string.Join(",",DataCore.GetTable("SELECT CONCAT('(',CONCAT_WS(',',"+string.Join(",",arrayColumns.Select(x => "QUOTE("+x+")"))+"),')') Line FROM "+table+" WHERE "+where)
					.Rows.Cast<DataRow>().Select(x => x["Line"].ToString()));
				listCommands.Add(("DELETE FROM "+table+" WHERE "+where,values=="" ? "" : "INSERT INTO "+table+" ("+string.Join(",",arrayColumns)+") VALUES "+values));
			}
			trialContext.Kept["rows"]=listCommands;
		}

		private static void PutBack(TrialContext trialContext) {
			foreach((string delete,string insert) in (List<(string Delete,string Insert)>)trialContext.Kept["rows"]) {
				DataCore.NonQ(delete);
				if(insert!="") {
					DataCore.NonQ(insert);
				}
			}
			if(trialContext.Keys.TryGetValue(GIVEN_UP,out long claimPaymentNum)) {//so that who may not delete it is refused for that, and not because it is gone
				DataCore.NonQ("DELETE FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPaymentNum));
				OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.Insert(new ClaimPayment { ClaimPaymentNum=claimPaymentNum,CheckDate=DateTime.Today,CheckAmt=600,CarrierName=CARRIER,ClinicNum=Rows.CLINIC,IsPartial=true },true);
			}
			if(trialContext.Keys.TryGetValue(GIVEN_UP_ROW,out long claimProcNum)) {//the estimate, too
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimProcNum="+POut.Long(claimProcNum));
				OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(new ClaimProc { ClaimProcNum=claimProcNum,PatNum=trialContext.Keys["patient"],ProcNum=trialContext.Keys["crown"],PlanNum=trialContext.Keys["plan"],
					InsSubNum=trialContext.Keys["inssub"],Status=ClaimProcStatus.Estimate,ProcDate=DateTime.Today },true);
			}
		}
		#endregion Changed back

		#region Windows
		///<summary>Opens the window as the program does, does the action in it and presses the button. "" closes it without.</summary>
		public static DialogResult Show(TrialContext trialContext,Form form,Action<Form> action,string close="butSave_Click") {
			On(trialContext,form.GetType().Name,action,close);
			DialogResult dialogResult=form.ShowDialog();
			trialContext.Say("Closed with",dialogResult);
			return dialogResult;
		}

		///<summary>What to do in a window that a click opens.</summary>
		public static void On(TrialContext trialContext,string window,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[window]=x => {
				action(x);
				if(close!="") {
					Press(x,close);
				}
			};
		}

		///<summary>The Account module with the patient, as the main window has it, without that window.</summary>
		public static void InAccount(TrialContext trialContext,Action<ControlAccount> action) {
			long patNum=trialContext.Keys["patient"];
			using Form form=new Form { ShowInTaskbar=false };
			using ControlAccount controlAccount=new ControlAccount { Dock=DockStyle.Fill };
			form.Controls.Add(controlAccount);
			form.CreateControl();
			_=controlAccount.Handle;
			controlAccount.InitializeOnStartup();
			controlAccount.ModuleSelected(patNum);
			WindowParts.WaitForReads(() => Get<DataSet?>(controlAccount,"_dataSetMain")!=null);
			WaitForAging(controlAccount);//a click before it is done waits for it, too
			action(controlAccount);
			WaitForAging(controlAccount);
			SayClaims(trialContext);
			CheckSums(trialContext);
		}

		///<summary>Marks the procedures in the account.</summary>
		public static void SelectWork(ControlAccount controlAccount,params long[] arrayProcNums) {
			DataTable dataTable=Get<DataSet>(controlAccount,"_dataSetMain").Tables["account"]!;
			GridOD gridOD=Get<GridOD>(controlAccount,"gridAccount");
			gridOD.SetAll(false);
			for(int i=0;i<dataTable.Rows.Count;i++) {
				if(arrayProcNums.Contains(PIn.Long(dataTable.Rows[i]["ProcNum"].ToString()))) {
					gridOD.SetSelected(i,true);
				}
			}
		}

		///<summary>Edit Claim, as a double-click in the account opens it.</summary>
		public static DialogResult Edit(TrialContext trialContext,Action<Form> action,string close="butSave_Click",string claim="claim") {
			Claim? claimEdited=Claims.GetClaim(trialContext.Keys[claim]);
			if(claimEdited==null) {
				trialContext.Say("The claim is gone",true);
				return DialogResult.None;
			}
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claimEdited,Patients.GetPat(claimEdited.PatNum),Patients.GetFamily(claimEdited.PatNum));
			DialogResult dialogResult=Show(trialContext,formClaimEdit,action,close);
			trialContext.Keys["patient"]=claimEdited.PatNum;
			SayClaims(trialContext);
			CheckSums(trialContext);
			return dialogResult;
		}

		///<summary>Marks rows of Edit Claim's procedures; none for all.</summary>
		public static void SelectRows(Form formClaimEdit,params long[] arrayProcNums) {
			GridOD gridOD=Get<GridOD>(formClaimEdit,"gridProc");
			gridOD.SetAll(false);
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				if(arrayProcNums.Length==0 || arrayProcNums.Contains(((ClaimProc)gridOD.ListGridRows[i].Tag).ProcNum)) {
					gridOD.SetSelected(i,true);
				}
			}
		}

		public static void DoubleClick(object window,string grid,int row=0,int col=0) {
			Press(window,grid+"_CellDoubleClick",window,new ODGridClickEventArgs(col,row,MouseButtons.Left));
		}

		///<summary>Types into a cell of a grid. column: its heading.</summary>
		public static void TypeCell(Form form,int row,string column,string text) {
			GridOD gridOD=Get<GridOD>(form,"gridMain");
			gridOD.ListGridRows[row].Cells[gridOD.Columns.GetIndex(column)].Text=text;
		}

		///<summary>The claims of the patient afterwards, without their keys.</summary>
		public static void SayClaims(TrialContext trialContext) {
			if(trialContext.IsOneOfTwo) {
				return;
			}
			foreach(Claim claim in Claims.Refresh(trialContext.Keys["patient"]).OrderBy(x => x.ClaimNum)) {
				trialContext.Say("Claim",claim.ClaimType+" "+claim.ClaimStatus+", fee "+Text(claim.ClaimFee)+", estimate "+Text(claim.InsPayEst)+", paid "+Text(claim.InsPayAmt)+", write-off "+Text(claim.WriteOff)
					+", "+ClaimProcs.RefreshForClaim(claim.ClaimNum).Count+" rows");
			}
		}

		///<summary>After two people did something to one claim: how many lines of each kind the Audit Trail has of the patient, and how many signals went out. Whoever is refused must have left
		///nothing at all, so the allowed row of a refusal names the numbers of one person alone.</summary>
		public static void SayWritten(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			DataTable table=DataCore.GetTable("SELECT PermType,COUNT(*) FROM securitylog WHERE PatNum="+POut.Long(patNum)+" GROUP BY PermType ORDER BY PermType");
			trialContext.Say("Written","lines "+string.Join(", ",table.Rows.Cast<DataRow>().Select(x => (EnumPermType)PIn.Int(x[0].ToString())+" "+x[1]))
				+"; signals "+DataCore.GetScalar("SELECT COUNT(*) FROM signalod WHERE FKeyType='PatNum' AND FKey="+POut.Long(patNum)));
		}

		public static string Text(double amount) {
			return amount.ToStringNetFx("F2",CultureInfo.InvariantCulture);
		}
		#endregion Windows

		#region Sums
		///<summary>What must be true of the family after each action that moves money, on each side by itself: what the claims were paid makes up a finished check, the claim says what its rows say, and
		///the aging says what the account does. It throws when it is not, so that two sides that are wrong alike are found as well. It shows the account first, which stores the aging, as the program
		///does. A patient of the start's old rows is left out: there the sums are wrong from the beginning.</summary>
		public static void CheckSums(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			if(trialContext.Kind!="" || trialContext.IsOneOfTwo) {
				return;
			}
			Family family=Patients.GetFamily(patNum);
			AccountModules.LoadData loadData=AccountModules.GetAll(family.Guarantor.PatNum,DateTime.MinValue,DateTime.MaxValue,true,false,false,false,false,false);
			string patNums=string.Join(",",family.GetPatNums().Select(x => POut.Long(x)));
			CheckNone("SELECT COUNT(*) FROM claimpayment c WHERE c.IsPartial=0 AND c.ClaimPaymentNum IN (SELECT ClaimPaymentNum FROM claimproc WHERE PatNum IN ("+patNums+") AND ClaimPaymentNum>0) "
				+"AND ABS(c.CheckAmt-COALESCE((SELECT SUM(i.InsPayAmt) FROM claimproc i WHERE i.ClaimPaymentNum=c.ClaimPaymentNum),0))>0.005","finished checks of insurance are not the sum of what they paid");
			CheckNone("SELECT COUNT(*) FROM claim c WHERE c.PatNum IN ("+patNums+") AND ABS(c.InsPayAmt-COALESCE((SELECT SUM(i.InsPayAmt) FROM claimproc i WHERE i.ClaimNum=c.ClaimNum),0))>0.005",
				"claims do not say what their rows were paid");
			decimal account=0;
			foreach(DataTable dataTable in loadData.DataSetMain.Tables.Cast<DataTable>().Where(x => x.TableName.StartsWith("account",StringComparison.Ordinal))) {
				account+=dataTable.Rows.Cast<DataRow>().Sum(x => (decimal)x["chargesDouble"]-(decimal)x["creditsDouble"]);
			}
			Patient guarantor=Patients.GetPat(family.Guarantor.PatNum);
			trialContext.Say("The family owes",account.ToString("F2",CultureInfo.InvariantCulture)+" by the account, "+Text(guarantor.BalTotal)+" by the aging");
			if(Math.Abs((double)account-guarantor.BalTotal)>0.005) {
				throw new InvalidOperationException("The aging does not say what the account does: "+account+", family "+guarantor.BalTotal+".");
			}
		}

		///<summary>The same after an action that only few may do. The account is shown and aged by the program itself on both sides: everybody with the Account module may age a family, so that save sent
		///again by them says nothing about the action.</summary>
		public static void CheckSumsUnasked(TrialContext trialContext) {
			RoutedConnection.Arrange(() => CheckSums(trialContext));
		}

		private static void CheckNone(string command,string what) {
			string count=DataCore.GetScalar(command);
			if(count!="0") {
				throw new InvalidOperationException(count+" "+what+".");
			}
		}
		#endregion Sums
	}
}
