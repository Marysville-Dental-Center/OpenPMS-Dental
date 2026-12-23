// ACCT-DELIVERY (docs/specs/account-claim-delivery.md; docs/port-notes/ACCT-DELIVERY.md): the Account module with claims whose deliveries were read,
// on the scratch database (Fb2Db), never shown: the rows' words, the selection and the scroll position kept, the account's data without the words
// (statements are made from such data), an answer for another patient dropped, and a refresh that shows them at once. The answer goes in through
// the module's own ClaimDelivery_Apply. Synthetic patients and a made-up procedure code only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class AccountClaimDeliveryDbTests {
		private const string CODE="Z8120";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static readonly (string status,ClaimDeliveryState state,string words)[] _arrayClaims={
			("S",new ClaimDeliveryState { Kind=ClaimDeliveryKind.Sending },"\r\nSent\r\n"),
			("W",new ClaimDeliveryState { Kind=ClaimDeliveryKind.Failed },"\r\nWaiting to Send (last try failed)\r\n"),
			("S",new ClaimDeliveryState { Kind=ClaimDeliveryKind.Failed,IsMayBeWithPayer=true },"\r\nFailed: check with the payer before resending\r\n"),
			("S",new ClaimDeliveryState { Kind=ClaimDeliveryKind.Delivered,Text="Delivered",Reason="EX-55501" },"\r\nDelivered (payer's claim number EX-55501)\r\n"),
			("S",new ClaimDeliveryState { Kind=ClaimDeliveryKind.Delivered,Text="Delivered",Reason="EX-2026120700412345-0000098765-0000012345-0000067890" },"\r\nDelivered ("),
		};

		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
			if(ProcedureCodes.GetProcCode(CODE).CodeNum==0) {
				ProcedureCodeT.CreateProcCode(CODE);
			}
		}

		private static long InsertClaim(Patient patient,InsuranceInfo insuranceInfo,string status) {
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",100);
			InsSub insSub=insuranceInfo.PriInsSub;
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus=status,
				DateService=procedure.ProcDate,DateSent=procedure.ProcDate,ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,ClaimFee=100 };
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=100,InsPayEst=80,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,
				ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,LineNumber=1 });
			return claim.ClaimNum;
		}

		[TestMethod]
		public void Account_ClaimsDeliveries_InTheList_NotInTheData_SelectionAndPlaceKept() {
			Patient patient=PatientT.CreatePatient(MethodBase.GetCurrentMethod()!.Name);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Dental Benefits");
			List<long> listClaimNums=_arrayClaims.Select(x => InsertClaim(patient,insuranceInfo,x.status)).ToList();
			Dictionary<long,ClaimDeliveryState> dictStates=Enumerable.Range(0,listClaimNums.Count).ToDictionary(x => listClaimNums[x],x => _arrayClaims[x].state);
			StaRunner.Run(() => {
				using ControlAccount controlAccount=new ControlAccount { Bounds=new System.Drawing.Rectangle(0,0,1400,800) };
				controlAccount.InitializeOnStartup();
				controlAccount.ModuleSelected(patient.PatNum);
				Check(controlAccount,patient.PatNum,listClaimNums,dictStates);
			});
		}

		private static void Check(ControlAccount controlAccount,long patNum,List<long> listClaimNums,Dictionary<long,ClaimDeliveryState> dictStates) {
			GridOD gridAccount=(GridOD)Get(controlAccount,"gridAccount");
			List<DataRow> listDataRows=((DataSet)Get(controlAccount,"_dataSetMain")).Tables["account"]!.Select().ToList();
			List<string> listBefore=GetTexts(gridAccount);
			Apply(controlAccount,patNum+1,dictStates);
			CollectionAssert.AreEqual(listBefore,GetTexts(gridAccount),"An answer for another patient changes nothing.");
			int[] arrayRows=listClaimNums.Select(x => listDataRows.FindIndex(y => AccountClaimDelivery.GetClaimNum(y)==x)).ToArray();
			Assert.IsTrue(arrayRows.All(x => x>=0),"Every claim has its row.");
			gridAccount.SetSelected(arrayRows[1],true);
			gridAccount.SetSelected(arrayRows[3],true);
			int[] arraySelected=gridAccount.SelectedIndices;
			Apply(controlAccount,patNum,dictStates);
			CollectionAssert.AreEqual(arraySelected,gridAccount.SelectedIndices,"The selection stays.");
			int scrollValue=gridAccount.ScrollValue;
			gridAccount.ScrollToEnd();
			Assert.AreEqual(gridAccount.ScrollValue,scrollValue,"The list opens at its end and stays there when a row gets longer.");
			List<string> listAfter=GetTexts(gridAccount);
			for(int i=0;i<arrayRows.Length;i++) {
				StringAssert.Contains(listAfter[arrayRows[i]]+"\r\n",_arrayClaims[i].words);
				string description=listDataRows[arrayRows[i]]["description"].ToString()!;
				Assert.IsFalse(description.Contains("Delivered") || description.Contains("ailed"),"The account's data keeps its own words: "+description);
			}
			for(int i=0;i<listAfter.Count;i++) {
				if(!arrayRows.Contains(i)) {
					Assert.AreEqual(listBefore[i],listAfter[i],"The other rows stay.");
				}
			}
			controlAccount.ModuleSelected(patNum);
			CollectionAssert.AreEqual(listAfter,GetTexts(gridAccount),"A refresh of the same patient shows them at once.");
		}

		private static List<string> GetTexts(GridOD gridAccount) {
			int indexColumn=Enumerable.Range(0,gridAccount.Columns.Count).First(x => gridAccount.Columns[x].Heading=="Description");
			return Enumerable.Range(0,gridAccount.ListGridRows.Count).Select(x => gridAccount.ListGridRows[x].Cells[indexColumn].Text).ToList();
		}

		private static void Apply(ControlAccount controlAccount,long patNum,Dictionary<long,ClaimDeliveryState> dictStates) {
			Type typeAsk=typeof(ControlAccount).GetNestedType("ClaimDeliveryAsk",BindingFlags.NonPublic)!;
			object claimDeliveryAsk=Activator.CreateInstance(typeAsk,true)!;
			typeAsk.GetField("PatNum")!.SetValue(claimDeliveryAsk,patNum);
			typeof(ControlAccount).GetMethod("ClaimDelivery_Apply",FLAGS)!.Invoke(controlAccount,new object[] { claimDeliveryAsk,dictStates });
		}

		private static object Get(object target,string name) {
			return target.GetType().GetField(name,FLAGS)!.GetValue(target)!;
		}
	}
}
