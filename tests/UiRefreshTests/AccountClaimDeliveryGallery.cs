// ACCT-DELIVERY (docs/specs/account-claim-delivery.md; docs/port-notes/ACCT-DELIVERY.md): the Account module with claims whose deliveries were read:
// delivered (one with a long payer reference), failed, failed and tried again automatically, failed and perhaps with the payer, waiting after a failure, and sent as today. The states
// go in through the module's own ClaimDelivery_Apply, as the read gives them. Checks: the rows' words, the selection kept, the account's data
// without them (statements are made from such data), and an answer for another patient dropped. With OPMS_ACCTDELIVERY_GALLERY (a folder) also the
// pictures: before/ and after/account-<100|150>.png. Fictional practice (DocScreenshots' sample) in a
// scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class AccountClaimDeliveryGallery {
		public const string VARIABLE_FOLDER="OPMS_ACCTDELIVERY_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly (string status,string delivery)[] _arrayClaims={
			("S","sending"),("W","failed"),("S","failed-retried"),("S","failed-payer"),("S","failed"),("S","delivered-long"),("S","delivered"),
		};
		private static readonly string[] _arrayWords={
			"\r\nSent\r\n","Waiting to Send (last try failed)","Failed: tried again automatically","Failed: check with the payer before resending","\r\nFailed\r\n",
			"Delivered (","Delivered (",
		};

		private static ClaimDeliveryState MakeState(string delivery) {
			ClaimDeliveryState claimDeliveryState=ClaimDeliveryGallery.MakeState(delivery.StartsWith("failed",StringComparison.Ordinal) ? "failed"
				: delivery.StartsWith("delivered",StringComparison.Ordinal) ? "delivered" : delivery);
			claimDeliveryState.IsRetriedByApi=delivery=="failed-retried";
			claimDeliveryState.IsMayBeWithPayer=delivery=="failed-payer";
			if(delivery=="delivered-long") {
				claimDeliveryState.Reason="EX-2026120700412345-0000098765";
			}
			return claimDeliveryState;
		}

		[TestMethod]
		public void Account_ClaimsDeliveries_InTheList_NotInTheData_TheSelectionKept() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					Prefs.UpdateBool(PrefName.AccountShowPaymentNums,true);
					Dictionary<long,ClaimDeliveryState> dictStates=new Dictionary<long,ClaimDeliveryState>();
					List<long> listClaimNums=new List<long>();
					foreach((string status,string delivery) in _arrayClaims) {
						long claimNum=InsertClaim(patNum,status);
						listClaimNums.Add(claimNum);
						dictStates.Add(claimNum,MakeState(delivery));
					}
					using(ControlAccount controlAccount=new ControlAccount()) {
						controlAccount.InitializeOnStartup();
						controlAccount.ModuleSelected(patNum);
						Check(controlAccount,patNum,listClaimNums,dictStates);
					}
					if(string.IsNullOrEmpty(folder)) {
						return;
					}
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(string side in new[] { "before","after" }) {
							Directory.CreateDirectory(Path.Combine(folder,side));
							foreach(float scale in new[] { 1f,1.5f }) {
								DocScreenshots.Save(Path.Combine(folder,side),"account-"+(int)Math.Round(scale*100),listSaved,listFailed,
									() => DocScreenshots.DrawModule(EnumModuleType.Account,new ControlAccount(),control => {
										((ControlAccount)control).InitializeOnStartup();
										((ControlAccount)control).ModuleSelected(patNum);
										if(side=="after") {
											Apply((ControlAccount)control,patNum,dictStates);
										}
									},scale));
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					Console.WriteLine("The scratch database was not dropped ("+ex.GetType().Name+"); drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static void Check(ControlAccount controlAccount,long patNum,List<long> listClaimNums,Dictionary<long,ClaimDeliveryState> dictStates) {
			GridOD gridAccount=(GridOD)Get(controlAccount,"gridAccount");
			DataTable table=((DataSet)Get(controlAccount,"_dataSetMain")).Tables["account"]!;
			List<string> listBefore=GetTexts(gridAccount);
			Apply(controlAccount,patNum+1,dictStates);
			CollectionAssert.AreEqual(listBefore,GetTexts(gridAccount),"An answer for another patient changes nothing.");
			int[] arrayRows=listClaimNums.Select(x => table.Rows.Cast<DataRow>().ToList().FindIndex(y => AccountClaimDelivery.GetClaimNum(y)==x)).ToArray();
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
				StringAssert.Contains(listAfter[arrayRows[i]],_arrayWords[i],_arrayClaims[i].delivery);
				string description=table.Rows[arrayRows[i]]["description"].ToString()!;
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

		///<summary>The module's own ClaimDelivery_Apply with what a read for patNum answered.</summary>
		private static void Apply(ControlAccount controlAccount,long patNum,Dictionary<long,ClaimDeliveryState> dictStates) {
			Type typeAsk=typeof(ControlAccount).GetNestedType("ClaimDeliveryAsk",BindingFlags.NonPublic)!;
			object claimDeliveryAsk=Activator.CreateInstance(typeAsk,true)!;
			typeAsk.GetField("PatNum")!.SetValue(claimDeliveryAsk,patNum);
			typeof(ControlAccount).GetMethod("ClaimDelivery_Apply",FLAGS)!.Invoke(controlAccount,new object[] { claimDeliveryAsk,dictStates });
		}

		private static object Get(object target,string name) {
			return target.GetType().GetField(name,FLAGS)!.GetValue(target)!;
		}

		///<summary>A primary claim for the patient's last completed procedure.</summary>
		private static long InsertClaim(long patNum,string status) {
			Procedure procedure=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C).OrderByDescending(x => x.ProcDate).First();
			InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(patNum)[0].InsSubNum);
			Claim claim=new Claim {
				PatNum=patNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus=status,
				DateService=procedure.ProcDate,DateSent=procedure.ProcDate.AddDays(1),ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,
				ClaimFee=procedure.ProcFee,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
			};
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc {
				ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=procedure.ProcFee,InsPayEst=Math.Round(procedure.ProcFee*0.8,2),
				AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,BaseEst=procedure.ProcFee*0.8,ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,
				CodeSent=ProcedureCodes.GetStringProcCode(procedure.CodeNum),LineNumber=1,
			});
			return claim.ClaimNum;
		}
	}
}
