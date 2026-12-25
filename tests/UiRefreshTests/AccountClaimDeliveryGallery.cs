// ACCT-DELIVERY (docs/specs/account-claim-delivery.md; docs/port-notes/ACCT-DELIVERY.md): the Account module with claims whose deliveries were read:
// delivered (one with a long payer reference), failed, failed and tried again automatically, failed and perhaps with the payer, waiting after a failure, and sent as today. The states
// go in through the module's own ClaimDelivery_Apply, as the read gives them. Opt-in: OPMS_ACCTDELIVERY_GALLERY names the folder; before/ and
// after/account-<100|150>.png. The checks are FB2Tests.AccountClaimDeliveryDbTests'. Fictional practice (DocScreenshots' sample) in a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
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
		public void Gallery_AccountClaimDeliveries_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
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
					foreach((string status,string delivery) in _arrayClaims) {
						long claimNum=InsertClaim(patNum,status);
						dictStates.Add(claimNum,MakeState(delivery));
					}
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(string side in new[] { "before","after" }) {
							Directory.CreateDirectory(Path.Combine(folder!,side));
							foreach(float scale in new[] { 1f,1.5f }) {
								DocScreenshots.Save(Path.Combine(folder!,side),"account-"+(int)Math.Round(scale*100),listSaved,listFailed,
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
			Assert.AreEqual(4,listSaved.Count);
		}

		///<summary>The module's own ClaimDelivery_Apply with what a read for patNum answered.</summary>
		internal static void Apply(ControlAccount controlAccount,long patNum,Dictionary<long,ClaimDeliveryState> dictStates) {
			Type typeAsk=typeof(ControlAccount).GetNestedType("ClaimDeliveryAsk",BindingFlags.NonPublic)!;
			object claimDeliveryAsk=Activator.CreateInstance(typeAsk,true)!;
			typeAsk.GetField("PatNum")!.SetValue(claimDeliveryAsk,patNum);
			typeof(ControlAccount).GetMethod("ClaimDelivery_Apply",FLAGS)!.Invoke(controlAccount,new object[] { claimDeliveryAsk,dictStates });
		}

		///<summary>A primary claim for the patient's last completed procedure.</summary>
		internal static long InsertClaim(long patNum,string status) {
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
