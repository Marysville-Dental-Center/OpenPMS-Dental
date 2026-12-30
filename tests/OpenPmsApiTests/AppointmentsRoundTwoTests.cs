// MA-ROUTE-APPT, round two (docs/port-notes/MA-ROUTE-APPT.md, "Parity"): what the OpenPMS API serves since its round two, called as the program needs it: against the
// stand-in. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentsRoundTwoTests {
		private AppointmentsApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AppointmentsApiKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static void AssertJson(string expected,JsonNode? jsonNode) {
			ProceduresApiKit.AssertJson(expected,AppointmentsApiKit.WithoutZones(jsonNode));
		}

		#region Edit Appointment
		[TestMethod]
		public void APinnedOne_IsSavedAsAtOK_WithoutItsEntry_AndOneThatWasThereIsNotNew() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			AppointmentEdits.Save(new AppointmentEditSave(appointment,appointmentOld) { IsPinned=true },null);
			AssertJson("{'Appointment':{},'ProcNums':[],'AptNum':61,'IsNew':false,'IsPinned':true}",_kit.GetBody());
			B.Appointment appointmentNew=AppointmentsApiKit.MakeAppointment(0,x => x.AptStatus=B.ApptStatus.Planned);
			AppointmentEdits.Save(new AppointmentEditSave(appointmentNew,null) { IsPinned=true,IsNew=true },null);
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["IsPinned"]!,"A planned one of the Chart is entered when it is scheduled.");
			Assert.IsFalse(body.ContainsKey("IsDraft"));
			Assert.IsFalse(body.ContainsKey("IsNew"));
		}

		///<summary>Copy Appointment Structure in the schedule's menu.</summary>
		[TestMethod]
		public void ACopyOfItsStructure_IsANewUnscheduledOne_WithoutAPlace() {
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			B.Appointment appointmentCopy=B.Appointments.CopyStructure(AppointmentsApiKit.MakeAppointment(61));
			AppointmentEdits.Save(new AppointmentEditSave(appointmentCopy,null) { IsNew=true },null);
			JsonObject jsonObjectAppointment=_kit.GetBody()["Appointment"]!.AsObject();
			Assert.AreEqual("UnschedList",(string?)jsonObjectAppointment["AptStatus"]);
			Assert.IsFalse(jsonObjectAppointment.ContainsKey("AptDateTime") || jsonObjectAppointment.ContainsKey("Op"));
			Assert.AreNotEqual(0,appointmentCopy.AptNum,"The pinboard takes it by its number.");
			_kit.AssertRequests("POST /appointments/SaveEdit");
		}

		[TestMethod]
		public void LabCases_AreAttachedByTheSaveThatStoresTheAppointment() {
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit);
			AppointmentEdits.Save(new AppointmentEditSave(AppointmentsApiKit.MakeAppointment(0),null) { IsDraft=true,IsNew=true,LabCaseNums=new List<long> { 51,52 } },null);
			AssertJson("[51,52]",_kit.GetBody()["LabCaseNums"]);
			_kit.AssertRequests("POST /appointments/SaveEdit");
		}

		[TestMethod]
		public void ItsPlace_IsFittedAsWhereTheWindowWasOpened_AndTheReasonIsSaid() {
			(B.Appointment appointment,B.Appointment appointmentOld)=_kit.Open();
			string? reason="TooLong";
			_kit.ServePlaced(ApiOperations.SaveAppointmentEdit,(call,stored,answer) => {
				answer["Placement"]=reason==null ? "Kept" : reason=="TooLong" ? "Shortened" : "Unscheduled";
				answer["PlacementReason"]=reason;
			});
			AppointmentPlacedResult Save(bool isFromChart) {
				return AppointmentEdits.Save(new AppointmentEditSave(appointment,appointmentOld) { IsPlaceFitted=true,IsFromChart=isFromChart },null);
			}
			StringAssert.EndsWith(AppointmentL.GetPlacementText(Save(true)),"Automatically shortened to fit.");
			Assert.AreEqual("Chart",(string?)_kit.GetBody()["FitFrom"]);
			reason="Blockout";
			StringAssert.StartsWith(AppointmentL.GetPlacementText(Save(false)),"Appointment type cannot be scheduled on this blockout.");
			Assert.IsFalse(_kit.GetBody().ContainsKey("FitFrom"));
			reason="StartTaken";
			StringAssert.StartsWith(AppointmentL.GetPlacementText(Save(false)),"Appointment start time would overlap another appointment.");
			reason=null;
			Assert.AreEqual("",AppointmentL.GetPlacementText(Save(false)));
			Assert.AreEqual("",AppointmentL.GetPlacementText(new AppointmentPlacedResult()),"Or it is where the user sent it.");
		}

		[TestMethod]
		public void CancelOfOneThatWasNeverStored_IsEntered() {
			_kit.Api.Serve(ApiOperations.CancelUnsavedAppointment,call => null);
			AppointmentEdits.CancelUnsaved(5,new DateTime(2026,12,28,9,0,0));
			AssertJson("{'PatNum':5,'AptDateTime':'2026-12-28T09:00:00'}",_kit.GetBody());
			AppointmentEdits.CancelUnsaved(5,DateTime.MinValue);
			AssertJson("{'PatNum':5}",_kit.GetBody());
			_kit.AssertRequests("POST /appointments/CancelUnsaved","POST /appointments/CancelUnsaved");
		}

		///<summary>The quick add, and an appointment type's: they date the first visit of a new patient on the appointment's day.</summary>
		[TestMethod]
		public void ProceduresAddedInTheWindow_NameTheAppointmentsDay() {
			_kit.Api.Serve(ApiOperations.CreateProcedures,call => new JsonObject { ["Items"]=new JsonArray(call.Body["Entries"]!.AsArray().Select((x,i) => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.Procedure>(),ProceduresApiKit.MakeProcedure(90+i));
				return (JsonNode?)jsonObject;
			}).ToArray()) });
			AppointmentProcedures.Add(5,new List<B.Procedure> { ProceduresApiKit.MakeProcedure(0) },new DateTime(2026,12,28));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Appointment",(string?)body["Source"]);
			Assert.AreEqual("2026-12-28",(string?)body["AptDate"]);
			AppointmentProcedures.Add(5,new List<B.Procedure> { ProceduresApiKit.MakeProcedure(0) },DateTime.MinValue);
			Assert.IsFalse(_kit.GetBody().ContainsKey("AptDate"),"No day, no first visit.");
		}
		#endregion Edit Appointment

		#region Deletes
		[TestMethod]
		public void TheProcedureOfABreakBeforeADelete_IsKnown_AndThePinboardsClearSaysSo() {
			_kit.Api.Serve(ApiOperations.DeleteAppointments,call => new JsonObject { ["AptNums"]=call.Body["AptNums"]!.DeepClone(),
				["ProcNumsCompleted"]=call.Body["Broken"]==null ? AppointmentsApiKit.Nums() : AppointmentsApiKit.Nums(77) });
			AppointmentsDeleted appointmentsDeleted=AppointmentSaves.Delete(new long[] { 61 },AppointmentDeletePlace.Schedule,
				appointmentBroken:new AppointmentBroken { BreakType="Missed",BillingNote="Waive once" });
			AssertJson("{'BillingNote':'Waive once','BreakType':'Missed'}",_kit.GetBody()["Broken"]);
			CollectionAssert.AreEqual(new List<long> { 77 },appointmentsDeleted.ProcNumsCompleted);
			CollectionAssert.AreEqual(new List<long> { 77 },_kit.ListProcNumsCompleted,"Materials used");
			AppointmentSaves.Delete(new long[] { 62 },AppointmentDeletePlace.PinboardClear);
			AssertJson("{'AptNums':[62],'Source':'PinboardClear'}",_kit.GetBody());
		}

		[TestMethod]
		public void AProviderHidden_IsTakenOffTheScheduleAhead() {
			_kit.Api.Serve(ApiOperations.RemoveProvidersFromSchedule,call => new JsonObject { ["Count"]=4 });
			B.Providers.RemoveProvFromFutureSchedule(3);
			AssertJson("{'ProvNums':[3]}",_kit.GetBody());
			_kit.AssertRequests("POST /schedules/RemoveProviders");
			B.Providers.RemoveProvsFromFutureSchedule(new List<long> { 0 });
			_kit.AssertRequests();
			ApiRouting.FuncIsRoutedOverride=x => false;
			AppointmentsApiKit.AssertTouchesTheDatabase(() => B.Providers.RemoveProvFromFutureSchedule(3));
		}

		[TestMethod]
		public void AnEmployee_IsDeletedAsStored_OrRefusedInTheProgramsWords() {
			_kit.Api.Documents["/employees/8"]=new JsonObject { ["EmployeeNum"]=8 };
			_kit.Api.Serve(ApiOperations.DeleteEmployee,call => null,call => "/employees/8");
			B.Employees.Delete(8);
			Assert.AreEqual("*",_kit.Server.GetRequests().Single().GetHeader("If-Match"));
			_kit.AssertRequests("DELETE /employees/8");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"in_use","Not allowed to delete employee because of attached clock events.");
			ApiException apiException=Assert.Throws<ApiException>(() => B.Employees.Delete(8));
			Assert.AreEqual(409,apiException.Status);
			ApiRouting.FuncIsRoutedOverride=x => false;
			AppointmentsApiKit.AssertTouchesTheDatabase(() => B.Employees.Delete(8));
		}
		#endregion Deletes

		///<summary>With the area on or off, Update Provs on Future Appts names what it skipped as staff know it: patient, date and time, in the order of the schedule.</summary>
		[TestMethod]
		public void UpdateProvs_NamesTheAppointmentsItSkipped_NeverByNumber() {
			DateTime dateTime=new DateTime(2026,12,28,9,0,0);
			B.Appointment MakeSkipped(long aptNum,long patNum,DateTime dateTimeAppt) {
				return AppointmentsApiKit.MakeAppointment(aptNum,x => {
					x.PatNum=patNum;
					x.AptDateTime=dateTimeAppt;
				});
			}
			string text=ControlAppt.GetTextProvsSkipped(new List<B.Appointment> { MakeSkipped(987654,6,dateTime.AddDays(1)),MakeSkipped(987653,5,dateTime) },
				x => x.ConvertAll(y => new B.Patient { PatNum=y,LName="Sample"+(y==5 ? "" : "son"),FName="Pat",Preferred="",MiddleI="" }));
			StringAssert.StartsWith(text,"Done, except 2 appointment(s)");
			StringAssert.EndsWith(text,"\r\n\r\nSample, Pat  "+dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString()+"\r\nSampleson, Pat  "+dateTime.AddDays(1).ToShortDateString()+" "
				+dateTime.ToShortTimeString());
			Assert.IsFalse(text.Contains("98765"));
		}

		#region A copied view
		[TestMethod]
		public void ACopiedView_IsStoredByItsWindowsSave_AfterTheOneItIsACopyOf() {
			B.ApptView apptViewSource=new B.ApptView { ApptViewNum=8,Description="Doctors",ItemOrder=2,RowsPerIncr=1,ApptTimeScrollStart=new TimeSpan(8,0,0) };
			B.ApptView apptView=B.ApptViews.MakeCopy(apptViewSource);
			Assert.AreEqual(0,apptView.ApptViewNum);
			Assert.AreEqual("Doctors (copy)",apptView.Description);
			_kit.AssertRequests();
			_kit.Api.Serve(ApiOperations.CopyApptView,call => {
				B.ApptView apptViewStored=apptView.Copy();
				apptViewStored.ApptViewNum=10;
				apptViewStored.ItemOrder=3;
				return ApiRowValues.ToJson(ApiRowTables.Get(typeof(B.ApptView)),apptViewStored);
			});
			apptView.Description="Hygiene";
			AppointmentSetupSaves.SaveCopy(apptView,new List<B.ApptViewItem> { new B.ApptViewItem { OpNum=2 } },8);
			JsonObject jsonObjectView=_kit.GetBody()["View"]!.AsObject();
			Assert.AreEqual("Hygiene",(string?)jsonObjectView["Description"]);
			Assert.IsFalse(jsonObjectView.ContainsKey("ItemOrder"));
			Assert.IsFalse(jsonObjectView.ContainsKey("ApptViewNum"));
			Assert.AreEqual(2,(long)jsonObjectView["Items"]![0]!["OpNum"]!);
			Assert.AreEqual(10,apptView.ApptViewNum);
			Assert.AreEqual(3,apptView.ItemOrder);
			_kit.AssertRequests("POST /apptviews/8/Copy");
			StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(() => B.ApptViews.CopyView(8)).Message,"writes the database");
		}
		#endregion A copied view
	}
}
