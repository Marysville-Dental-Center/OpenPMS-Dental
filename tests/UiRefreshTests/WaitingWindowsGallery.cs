// READS-G (docs/port-notes/READS-G.md): the modules and the windows of claims, money, patients and the chart on DocScreenshots' fictional practice, while the answer of the OpenPMS API is on its way and when there is
// none, at 100% and 150%. Those of appointments are in ReadsApptGallery, the images in OpenPmsApiTests, Select Patient in SelectPatientWindowTests. Filled, they look as before, so there is no picture of that.
// Opt-in: OPMS_WAITING_WINDOWS_GALLERY names the folder; <window>-<loading|no-answer>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using UiRefreshTests.Scan;
using Claim=OpenPmsDentalBusiness.Claim;

namespace UiRefreshTests {
	[TestClass]
	public class WaitingWindowsGallery {
		public const string VARIABLE_FOLDER="OPMS_WAITING_WINDOWS_GALLERY";

		private sealed class Shown {
			public string Name="";
			public ApiArea Area;
			///<summary>Draws it at the scale; the action runs before the picture is taken.</summary>
			public Func<float,Action,Bitmap> FuncDraw=(scale,action) => throw new NotImplementedException();
		}

		[TestMethod]
		public void WaitingWindowsGallery_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					List<Shown> listShown=MakeModules(docSampleData).Concat(MakeWindows(docSampleData)).ToList();
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach(Shown shown in listShown) {
								foreach(bool isWaiting in new[] { true,false }) {
									if(!isWaiting && shown.Name=="edit-patient") {
										continue;//says that there is no answer in a message, and closes
									}
									FB3Gallery.Save(folder,shown.Name+(isWaiting ? "-loading-" : "-no-answer-")+(int)Math.Round(scale*100),listSaved,listFailed,() => DrawFromApi(shown,scale,isWaiting));
								}
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static List<Shown> MakeModules(DocSampleData docSampleData) {
			Shown make(string name,ApiArea apiArea,EnumModuleType enumModuleType,Func<UserControl> funcMake,Action<UserControl> actionSelect) {
				return new Shown { Name="module-"+name,Area=apiArea,FuncDraw=(scale,action) => DocScreenshots.DrawModule(enumModuleType,funcMake(),actionSelect,scale,control => action()) };
			}
			return new List<Shown> {
				make("appointments",ApiArea.Appointments,EnumModuleType.Appointments,() => new ControlAppt(),control => {
					((ControlAppt)control).InitializeOnStartup();
					((ControlAppt)control).ModuleSelected(docSampleData.PatNumSelected);
					((ControlAppt)control).ModuleSelected(docSampleData.DateAppointments);
				}),
				make("family",ApiArea.Patients,EnumModuleType.Family,() => new ControlFamily(),control => {
					((ControlFamily)control).InitializeOnStartup();
					((ControlFamily)control).ModuleSelected(docSampleData.PatNumSelected);
				}),
				make("account",ApiArea.Ledger,EnumModuleType.Account,() => new ControlAccount(),control => {
					((ControlAccount)control).InitializeOnStartup();
					((ControlAccount)control).ModuleSelected(docSampleData.PatNumSelected);
				}),
				make("treatment-plan",ApiArea.TreatmentPlans,EnumModuleType.TreatPlan,() => new ControlTreat(),control => {
					((ControlTreat)control).InitializeOnStartup();
					((ControlTreat)control).ModuleSelected(docSampleData.PatNumSelected);
				}),
				new Shown { Name="module-chart",Area=ApiArea.Clinical,FuncDraw=(scale,action) => FB3Gallery.DrawChart(docSampleData.PatNumSelected,scale,control => action()) } };
		}

		private static List<Shown> MakeWindows(DocSampleData docSampleData) {
			long patNum=docSampleData.PatNumSelected;
			Patient patient=Patients.GetPat(patNum);
			Family family=Patients.GetFamily(patNum);
			Procedure procedure=OpenPmsDentalBusiness.Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PatNum="+patNum+" ORDER BY ProcNum").Last();
			Payment payment=OpenPmsDentalBusiness.Crud.PaymentCrud.SelectMany("SELECT * FROM payment WHERE PatNum="+patNum+" ORDER BY PayNum").First();
			PatPlan patPlan=PatPlans.Refresh(patNum)[0];
			InsSub insSub=InsSubs.GetOne(patPlan.InsSubNum);
			Claim claim=new Claim { PatNum=patNum,ClaimType="P",ClaimStatus="W",ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,InsSubNum=insSub.InsSubNum,PlanNum=insSub.PlanNum,PatRelat=Relat.Self,
				DateService=docSampleData.DateAppointments,DateSent=docSampleData.DateAppointments,ClaimFee=100 };
			claim.ClaimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(claim);
			Shown make(string name,ApiArea apiArea,Func<FormODBase> funcMake) {
				return new Shown { Name=name,Area=apiArea,FuncDraw=(scale,action) => FB3Gallery.DrawDialogAt(funcMake(),scale,form => action()) };
			}
			return new List<Shown> {
				make("edit-patient",ApiArea.Patients,() => new FormPatientEdit { Patient=patient.Copy(),Family=family,IsNew=false }),
				make("edit-claim",ApiArea.Claims,() => new FormClaimEdit(claim.Copy(),patient.Copy(),family)),
				make("insurance-claims",ApiArea.Claims,() => new FormClaimsSend()),
				make("insurance-payments",ApiArea.Claims,() => new FormClaimPayList()),
				make("electronic-eobs",ApiArea.Claims,() => new FormEtrans835s()),
				make("edit-payment",ApiArea.Ledger,() => new FormPayment(patient.Copy(),family,payment.Clone(),false)),
				make("deposits",ApiArea.Ledger,() => new FormDeposits()),
				make("edit-procedure",ApiArea.Procedures,() => new FormProcEdit(procedure.Copy(),patient.Copy(),family)),
				make("perio-chart",ApiArea.Clinical,() => new FormPerio(patient.Copy())),
				make("medical",ApiArea.Clinical,() => new FormMedical(PatientNotes.Refresh(patNum,patient.Guarantor),patient.Copy())),
				make("recall-list",ApiArea.Recalls,() => new FormRecallList()),
				make("patient-forms",ApiArea.Images,() => new FormPatientForms { PatNum=patNum }) };
		}

		///<summary>The window itself asks, and the API has not answered yet, or does not answer at all.</summary>
		private static Bitmap DrawFromApi(Shown shown,float scale,bool isWaiting) {
			int threadIdWindow=Thread.CurrentThread.ManagedThreadId;
			ApiScreenSurroundings.FuncGetStreamOverride=async cancellationToken => {
				if(isWaiting) {
					await System.Threading.Tasks.Task.Delay(Timeout.Infinite,cancellationToken);
				}
				throw new ApiUnavailableException("",ApiException.GetNotAvailableText());
			};
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(!isWaiting);
			ApiRows.FuncGetSessionOverride=() => {//what asks without the stream
				if(Thread.CurrentThread.ManagedThreadId!=threadIdWindow) {//the window's own thread would wait for itself
					manualResetEventSlim.Wait();
				}
				throw new ApiUnavailableException("",ApiException.GetNotAvailableText());
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==shown.Area;
			if(shown.Area==ApiArea.Patients) {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients;//Edit Patient reads through the API only when it saves there
			}
			try {
				return shown.FuncDraw(scale,() => {
					DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(700);//the notice waits a moment before it shows
					while(DateTime.Now<dateTimeEnd) {
						DocScreenshots.Settle();
						Thread.Sleep(20);
					}
				});
			}
			finally {
				manualResetEventSlim.Set();
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiRouting.FuncIsRoutedOverride=null;
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
		}
	}
}
