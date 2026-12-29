// Insurance Claims' list beside other computers (docs/port-notes/READS-RD6.md, E1, E4 to E8): a claim that is not waiting any more is not sent again, and after a preview no other claim is selected.
// The window is opened on this run's scratch database; nothing is sent or printed. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Claim=OpenPmsDentalBusiness.Claim;

namespace ODOPTSTests {
	[TestClass]
	public class InsuranceClaimsListWindowTests {
		private readonly List<long> _listClaimNums=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-RD6",null,AccessRig.NewGroup(EnumPermType.ClaimView,EnumPermType.ClaimSend));
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_listClaimNums.Count>0) {//they would wait in every other test's list
				string claimNums=string.Join(",",_listClaimNums);
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum IN("+claimNums+")");
				DataCore.NonQ("DELETE FROM claim WHERE ClaimNum IN("+claimNums+")");
			}
		}

		private Claim NewClaim(string lastName,bool isPaper) {
			Patient patient=PatientT.CreatePatient(lastName);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Mutual "+lastName);
			if(isPaper) {
				DataCore.NonQ("UPDATE carrier SET NoSendElect="+POut.Enum(NoSendElectType.NoSendElect)+" WHERE CarrierNum="+POut.Long(insuranceInfo.ListCarriers[0].CarrierNum));
			}
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50) },insuranceInfo);
			SetStatus(claim,"W");
			_listClaimNums.Add(claim.ClaimNum);
			return claim;
		}

		///<summary>As another computer does it.</summary>
		private static void SetStatus(Claim claim,string claimStatus) {
			DataCore.NonQ("UPDATE claim SET ClaimStatus='"+claimStatus+"' WHERE ClaimNum="+POut.Long(claim.ClaimNum));
		}

		private static List<string> InWindow(Action<FormClaimsSend> action) {
			return AccessRig.Run(() => {
				using FormClaimsSend formClaimsSend=new FormClaimsSend { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				formClaimsSend.ShowDialog();
			},null,form => {
				if(form is FormClaimsSend formClaimsSend) {
					action(formClaimsSend);
				}
			});
		}

		private static List<long> GetShown(FormClaimsSend formClaimsSend) {
			return AccessRig.Get<GridOD>(formClaimsSend,"gridMain").ListGridRows.Select(x => ((ClaimSendQueueItem)x.Tag).ClaimNum).ToList();
		}

		private static List<long> GetSelected(FormClaimsSend formClaimsSend) {
			return AccessRig.Get<GridOD>(formClaimsSend,"gridMain").SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList();
		}

		[TestMethod]
		[DataRow("S",false)]
		[DataRow("R",false)]
		[DataRow("H",false)]
		[DataRow("S",true)]
		public void AClaimSentMeanwhile_LeavesTheSelectionAndTheList(string claimStatus,bool isPaper) {
			Claim claimSent=NewClaim("Sentmeanwhile",isPaper),claimWaiting=NewClaim("Waiting",isPaper);
			List<string> listMessages=InWindow(form => {
				CollectionAssert.IsSubsetOf(new[] { claimSent.ClaimNum,claimWaiting.ClaimNum },GetShown(form));
				SetStatus(claimSent,claimStatus);
				AccessRig.Call(form,"SelectClaims",new List<long> { claimSent.ClaimNum,claimWaiting.ClaimNum });
				AccessRig.Call(form,"RefreshAndValidateSelections");
				CollectionAssert.AreEqual(new[] { claimWaiting.ClaimNum },GetSelected(form),"Only these are sent.");
				CollectionAssert.DoesNotContain(GetShown(form),claimSent.ClaimNum);
			});
			Assert.AreEqual(1,listMessages.Count(x => x.StartsWith("WARNING: Some of the selected claims are not waiting to be sent any more.")),string.Join("\r\n---\r\n",listMessages));
			Assert.IsFalse(listMessages.Any(x => x.Contains("deleted")),string.Join("\r\n---\r\n",listMessages));
		}

		[TestMethod]
		public void AClaimPrintedMeanwhile_IsNotPrintedAgain() {
			Claim claim=NewClaim("Printed",true);
			List<string> listMessages=InWindow(form => {
				//The patient is gone too: a claim that is printed all the same stops at that, before any printer.
				SetStatus(claim,"S");
				DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(claim.PatNum));
				AccessRig.Call(form,"SelectClaims",new List<long> { claim.ClaimNum });
				AccessRig.Call(form,"toolBarButPrint_Click");
				CollectionAssert.DoesNotContain(GetShown(form),claim.ClaimNum);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\r\n---\r\n",listMessages));
			StringAssert.StartsWith(listMessages[0],"WARNING: Some of the selected claims are not waiting to be sent any more.");
		}

		///<summary>The form is filled again after a split, a resend and a change of the seat date.</summary>
		[TestMethod]
		public void EditClaimFilledAgain_HasEachQualifierOnce() {
			Claim claim=NewClaim("Qualifiers",false);
			AccessRig.Run(() => {
				using FormClaimEdit formClaimEdit=new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum)) {
					StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false
				};
				formClaimEdit.ShowDialog();
			},null,form => {
				if(!(form is FormClaimEdit formClaimEdit)) {
					return;
				}
				formClaimEdit.FillForm();
				Assert.AreEqual(Enum.GetValues<DateIllnessInjuryPregQualifier>().Length,AccessRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboDateIllnessQualifier").Items.Count);
				Assert.AreEqual(Enum.GetValues<DateOtherQualifier>().Length,AccessRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboDateOtherQualifier").Items.Count);
			});
		}

		///<summary>Finalize Payment's list of open claims: the carriers whose names begin with the typed letters come first, however they are typed.</summary>
		[TestMethod]
		public void OutstandingClaims_TheCarrierThatBeginsWithTheLettersComesFirst() {
			Claim claimBegins=NewClaim("Zeta",false),claimHolds=NewClaim("Alpha",false);
			SetStatus(claimBegins,"S");
			SetStatus(claimHolds,"S");
			DataCore.NonQ("UPDATE carrier INNER JOIN insplan ON insplan.CarrierNum=carrier.CarrierNum SET CarrierName='Vermillion Dental' WHERE PlanNum="+POut.Long(claimBegins.PlanNum));
			DataCore.NonQ("UPDATE carrier INNER JOIN insplan ON insplan.CarrierNum=carrier.CarrierNum SET CarrierName='Example Vermillion' WHERE PlanNum="+POut.Long(claimHolds.PlanNum));
			foreach(string typed in new[] { "Vermillion","vermillion" }) {
				CollectionAssert.AreEqual(new[] { claimBegins.ClaimNum,claimHolds.ClaimNum },
					Claims.GetOutstandingClaims(typed,DateTime.MinValue).Select(x => x.ClaimNum).Where(x => _listClaimNums.Contains(x)).ToList(),typed);
			}
		}

		///<summary>Two claims of one patient and one day, as for two plans, keep their places each time the list is read.</summary>
		[TestMethod]
		public void ClaimsOfOnePatientAndDay_AreInTheOrderTheyWereMade() {
			Claim claimFirst=NewClaim("Sameday",false);
			foreach(string claimStatus in new[] { "P","W","P","W","P" }) {
				Claim claim=claimFirst.Copy();
				claim.ClaimNum=0;
				Claims.Insert(claim);
				_listClaimNums.Add(claim.ClaimNum);
				SetStatus(claim,claimStatus);
			}
			CollectionAssert.AreEqual(_listClaimNums.OrderBy(x => x).ToList(),Claims.GetQueueList(0,0,0).Select(x => x.ClaimNum).Where(x => _listClaimNums.Contains(x)).ToList());
		}

		///<summary>Old rows can have NULL for a first name or a middle initial; the whole name was blank then.</summary>
		[TestMethod]
		public void APatientWithoutAMiddleInitialOrFirstName_HasTheirNameInEachList() {
			Claim[] arrayClaims=new[] { "Oldmiddle","Oldfirst","Whole" }.Select(x => NewClaim(x,false)).ToArray();
			string claimNums=string.Join(",",_listClaimNums);
			Patient[] arrayPatients=arrayClaims.Select(x => Patients.GetPat(x.PatNum)).ToArray();
			DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(arrayClaims[0].PatNum));
			DataCore.NonQ("UPDATE patient SET FName=NULL,MiddleI=NULL WHERE PatNum="+POut.Long(arrayClaims[1].PatNum));
			DataCore.NonQ("UPDATE patient SET MiddleI='Q' WHERE PatNum="+POut.Long(arrayClaims[2].PatNum));
			string[] arrayNames=new[] { arrayPatients[0].LName+", "+arrayPatients[0].FName,arrayPatients[1].LName+", ",arrayPatients[2].LName+", "+arrayPatients[2].FName };
			Assert.AreEqual(string.Join("|",arrayNames[0],arrayNames[1],arrayNames[2]+" Q"),
				string.Join("|",arrayClaims.Select(x => Claims.GetQueueList(x.ClaimNum,0,0).Single().PatName)),"Insurance Claims");
			void Check(string list,List<ClaimPaySplit> listClaimPaySplits) {
				Assert.AreEqual(string.Join("|",arrayNames),string.Join("|",arrayClaims.Select(x => listClaimPaySplits.Single(y => y.ClaimNum==x.ClaimNum).PatName)),list);
			}
			DataCore.NonQ("UPDATE claim SET ClaimStatus='S' WHERE ClaimNum IN("+claimNums+")");
			Check("Finalize Payment",Claims.GetOutstandingClaims("",DateTime.MinValue));
			Check("Edit Provider",arrayClaims.Select(x => x.ProvTreat).Distinct().SelectMany(x => Claims.GetOutstandingClaimsByProvider(x,DateTime.MinValue)).ToList());
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum IN("+claimNums+")");
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Enum(ClaimProcStatus.Received)+",InsPayAmt=50,ClaimPaymentNum=0 WHERE ClaimNum IN("+claimNums+")");
			Check("Insurance payments to correct",Claims.GetInsPayNotAttachedForFixTool());
			Check("Insurance Payment, older window",Claims.RefreshByCheckOld(0,true));
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum=900000001 WHERE ClaimNum IN("+claimNums+")");
			Check("Attached to a payment",Claims.GetAttachedToPayment(900000001));
		}

		[TestMethod]
		public void AfterAPreview_NoOtherClaimIsSelected() {
			Claim claimA=NewClaim("Preview",true),claimB=NewClaim("Preview",true);
			InWindow(form => {
				List<long> listClaimNumsShown=GetShown(form);
				int row=Math.Min(listClaimNumsShown.IndexOf(claimA.ClaimNum),listClaimNumsShown.IndexOf(claimB.ClaimNum));
				Claim claimPreviewed=listClaimNumsShown[row]==claimA.ClaimNum ? claimA : claimB;
				AccessRig.Call(form,"SelectClaims",new List<long> { claimPreviewed.ClaimNum });
				//The preview closes by itself for a claim whose patient is gone, and the claim has left the list, as after printing it.
				SetStatus(claimPreviewed,"S");
				DataCore.NonQ("DELETE FROM patient WHERE PatNum="+POut.Long(claimPreviewed.PatNum));
				AccessRig.Call(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,row,MouseButtons.Left));
				CollectionAssert.DoesNotContain(GetShown(form),claimPreviewed.ClaimNum);
				CollectionAssert.AreEqual(new List<long>(),GetSelected(form));
			});
		}

		///<summary>Insurance Payments opens with the right to create or to edit them; each of the two opens a payment there too.</summary>
		[TestMethod]
		[DataRow(EnumPermType.InsPayEdit,false)]
		[DataRow(EnumPermType.InsPayEdit,true)]
		[DataRow(EnumPermType.InsPayCreate,false)]
		public void InsurancePayments_WhoeverMayOpenTheList_OpensAPayment(EnumPermType permType,bool isPartial) {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=0,CarrierName="Example Mutual",IsPartial=isPartial };
			ClaimPayments.Insert(claimPayment);
			try {
				Security.CurUser=AccessRig.NewUser("Synthetic-RD6",null,AccessRig.NewGroup(permType));
				bool isOpened=false;
				List<string> listMessages=AccessRig.Run(() => {
					using FormClaimPayList formClaimPayList=new FormClaimPayList { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					formClaimPayList.ShowDialog();
				},null,form => {
					int row=AccessRig.Get<List<ClaimPayment>>(form,"_listClaimPayments").FindIndex(x => x.ClaimPaymentNum==claimPayment.ClaimPaymentNum);
					AccessRig.Get<GridOD>(form,"gridMain").SetSelected(row);
					AccessRig.Call(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,row,MouseButtons.Left));
					foreach(FormClaimPayBatch formClaimPayBatch in Application.OpenForms.OfType<FormClaimPayBatch>().ToList()) {
						isOpened=true;
						formClaimPayBatch.Close();
					}
				});
				Assert.IsTrue(isOpened,string.Join("\r\n---\r\n",listMessages));
				//A finished payment opens for looking without the right to edit it, and the window says so, as before.
				Assert.IsFalse(listMessages.Any(x => x.Contains("Insurance Payment Create")),string.Join("\r\n---\r\n",listMessages));
			}
			finally {
				DataCore.NonQ("DELETE FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			}
		}
	}
}
