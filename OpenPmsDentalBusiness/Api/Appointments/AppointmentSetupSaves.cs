// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.13 and 4.14): the setup of the appointment book through the OpenPMS API: an appointment view with its rows, their
// order, the view a user picked, and the lists of operatories and appointment types saved whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentSetupSaves {
		#region Appointment views
		private static ApiRowTable TableView => ApiRowTables.Get(typeof(ApptView));

		///<summary>Saves the view with its rows: operatories, providers and elements, each area's elements in their order. apptViewOld and listItemsOld: as the window loaded
		///them; null for a view that is not stored. A row that was there keeps its key. The number is put into apptView. Items made for the removed mobile app are neither
		///sent nor changed.</summary>
		public static void SaveView(ApptView apptView,List<ApptViewItem> listItems,ApptView? apptViewOld,List<ApptViewItem>? listItemsOld) {
			List<ApptViewItem> listOld=(listItemsOld??new List<ApptViewItem>()).FindAll(x => !x.IsMobile);
			JsonObject body=new JsonObject { ["ApptViewNum"]=AppointmentCalls.ToKey(apptViewOld?.ApptViewNum??0) };
			PutView(body,apptView,listItems,listOld,isPlaceSent:apptViewOld==null);
			SetupListSave<JsonObject> setupListSave=new SetupListSave<JsonObject>(apptView,body.ToJsonString(),"appointment view",ApiOperations.SaveApptView,x => body);
			if(apptViewOld!=null) {
				setupListSave.OperationRead=ApiOperations.GetApptViewWhole;
				setupListSave.PathValues=AppointmentCalls.Path("ApptViewNum",apptViewOld.ApptViewNum);
				setupListSave.IsPathOfReadOnly=true;
				setupListSave.FuncIsAsLoaded=x => IsAsLoaded(apptViewOld,listOld,x);
			}
			long apptViewNum=SetupListsApi.GetLong(SetupListCalls.Save(setupListSave)!.Value!["ApptViewNum"]);
			apptView.ApptViewNum=apptViewNum>0 ? apptViewNum : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveApptView.OperationId,"ApptViewNum");
		}

		private static void PutView(JsonObject body,ApptView apptView,List<ApptViewItem> listItems,List<ApptViewItem> listOld,bool isPlaceSent) {
			foreach(ApiRowField apiRowField in TableView.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update)
				&& (isPlaceSent || x.Column.Name!=nameof(ApptView.ItemOrder))))//else its place is the list's
			{
				body[apiRowField.Column.Name]=ApiRowValues.ToSend(TableView,apiRowField,apptView);
			}
			List<ApptViewItem> listOldLeft=listOld.ToList();
			body["Items"]=new JsonArray(listItems.Select(x => {
				ApptViewItem? apptViewItemOld=listOldLeft.Find(y => GetContent(y)==GetContent(x));
				if(apptViewItemOld!=null) {
					listOldLeft.Remove(apptViewItemOld);
				}
				return (JsonNode?)ToItem(x,apptViewItemOld?.ApptViewItemNum??0);
			}).ToArray());
		}

		private static bool IsAsLoaded(ApptView apptViewOld,List<ApptViewItem> listItemsOld,JsonObject jsonObjectStored) {
			string operationId=ApiOperations.GetApptViewWhole.OperationId;
			if(TableView.Fields.Any(x => x.Column.Uses.HasFlag(ApiRowUse.Update) && x.Column.Name!=nameof(ApptView.ItemOrder)
				&& !ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,apptViewOld),ApiRowValues.FromAnswer(x,jsonObjectStored,operationId))))
			{
				return false;
			}
			if(!(jsonObjectStored["Items"] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"Items");
			}
			HashSet<long> hashSetStored=jsonArray.Select(x => SetupListsApi.GetLong(x?["ApptViewItemNum"])).ToHashSet();
			//Every save of a view that changes a row gives it another key or leaves it out, but an element's color or place: those two are looked at too.
			return hashSetStored.SetEquals(listItemsOld.Select(x => x.ApptViewItemNum)) && listItemsOld.TrueForAll(x => {
				JsonNode jsonNodeStored=jsonArray.First(y => SetupListsApi.GetLong(y?["ApptViewItemNum"])==x.ApptViewItemNum)!;
				return SetupListsApi.GetLong(jsonNodeStored["ElementOrder"])==x.ElementOrder && SetupListsApi.GetLong(jsonNodeStored["ElementColor"])==x.ElementColor.ToArgb();
			});
		}

		///<summary>What a row shows, whatever its color and place.</summary>
		private static (long,long,string,long,long) GetContent(ApptViewItem apptViewItem) {
			return (apptViewItem.OpNum,apptViewItem.ProvNum,apptViewItem.ElementDesc??"",apptViewItem.ApptFieldDefNum,apptViewItem.PatFieldDefNum);
		}

		private static JsonObject ToItem(ApptViewItem apptViewItem,long apptViewItemNum) {
			return new JsonObject {
				["ApptViewItemNum"]=AppointmentCalls.ToKey(apptViewItemNum),
				["OpNum"]=AppointmentCalls.ToKey(apptViewItem.OpNum),
				["ProvNum"]=AppointmentCalls.ToKey(apptViewItem.ProvNum),
				["ElementDesc"]=SetupListCalls.ToText(apptViewItem.ElementDesc),
				["ElementColor"]=apptViewItem.ElementColor.ToArgb(),
				["ElementAlignment"]=apptViewItem.ElementAlignment.ToString(),
				["ApptFieldDefNum"]=AppointmentCalls.ToKey(apptViewItem.ApptFieldDefNum),
				["PatFieldDefNum"]=AppointmentCalls.ToKey(apptViewItem.PatFieldDefNum),
			};
		}

		public static void DeleteView(long apptViewNum) {
			SetupListCalls.Delete(ApiOperations.GetApptViewWhole,ApiOperations.DeleteApptView,"ApptViewNum",apptViewNum);
		}

		///<summary>Stores the copy of a view as its window has it, after the view it was copied from, with its line in the Audit Trail: nothing is stored before the window's OK. The
		///copy gets its number and its place.</summary>
		public static void SaveCopy(ApptView apptView,List<ApptViewItem> listItems,long apptViewNumCopied) {
			JsonObject jsonObjectView=new JsonObject();
			PutView(jsonObjectView,apptView,listItems,new List<ApptViewItem>(),isPlaceSent:false);
			ApiOperation apiOperation=ApiOperations.CopyApptView;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(apptView,apiOperation,new JsonObject { ["View"]=jsonObjectView },null,
				AppointmentCalls.Path("ApptViewNum",apptViewNumCopied),isCreating:true,what:"appointment view").Value!;
			ApptView apptViewStored=(ApptView)ApiRowValues.FromJson(TableView,jsonObject,apiOperation.OperationId);
			apptView.ApptViewNum=apptViewStored.ApptViewNum>0 ? apptViewStored.ApptViewNum : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"ApptViewNum");
			apptView.ItemOrder=apptViewStored.ItemOrder;
		}

		///<summary>The views of one clinic in the order given, first to last: one request with those whose place changes. Returns whether any did.</summary>
		public static bool ReorderViews(List<ApptView> listApptViews) {
			return SetupListsApi.Reorder(ApiOperations.ReorderApptViews,"ApptViewNum","ItemOrder",listApptViews,x => x.ApptViewNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
		}

		private static readonly BackgroundSaves _backgroundSaves=new BackgroundSaves();

		///<summary>The view the signed-in user opened for the clinic. Nobody waits for it, and nobody is told when it could not be stored: the module opens with the view
		///before it.</summary>
		public static void SetUserView(long clinicNum,long apptViewNum) {
			ApiSession apiSession=SetupListCalls.GetSession();//of the user signed in now
			_backgroundSaves.Run(() => apiSession.Send<JsonObject>(new ApiCall(ApiOperations.SetUserApptView) { IsBackground=true,IdempotencyKey=Guid.NewGuid().ToString("N"),
				Body=new JsonObject { ["ApptViewNum"]=AppointmentCalls.ToKey(apptViewNum),["ClinicNum"]=AppointmentCalls.ToKey(clinicNum) } }));
		}

		///<summary>Waits for what SetUserView is still sending, at most this long.</summary>
		public static void WaitForUserView(TimeSpan timeSpanMax) {
			_backgroundSaves.WaitForClosing(timeSpanMax);
		}
		#endregion Appointment views

		#region Lists saved whole
		///<summary>All operatories, in their order; new ones get their numbers. None may be left out: one no longer used is hidden. funcGetWebSchedDefNums: the appointment types of
		///Web Sched, of both kinds, an operatory is to take; null when they do not change.</summary>
		public static void SaveOperatories(List<Operatory> listNew,List<Operatory> listOld,Func<Operatory,List<long>?> funcGetWebSchedDefNums) {
			new ApiRowAdapter<Operatory>(ApiRowTables.Get<Operatory>(),SetupListCalls.GetSession).Sync(listNew,listOld,null,x => {
				List<long>? listDefNums=funcGetWebSchedDefNums(x);
				return listDefNums==null ? null : new JsonObject { ["WebSchedDefNums"]=AppointmentCalls.ToArray(listDefNums) };
			});
		}

		///<summary>Both kinds of Web Sched appointment types the operatory is to take, or null when they are what its links say. A kind the window did not look at (null) stays.</summary>
		public static List<long>? GetWebSchedDefNumsChanged(Operatory operatory,List<DefLink> listDefLinksNewPat,List<DefLink> listDefLinksExistingPat) {
			List<long> listNewPat=listDefLinksNewPat.FindAll(x => x.FKey==operatory.OperatoryNum).ConvertAll(x => x.DefNum);
			List<long> listExistingPat=listDefLinksExistingPat.FindAll(x => x.FKey==operatory.OperatoryNum).ConvertAll(x => x.DefNum);
			List<long> listDefNums=(operatory.ListWSNPAOperatoryDefNums??listNewPat).Concat(operatory.ListWSEPOperatoryDefNums??listExistingPat).Distinct().ToList();
			return listDefNums.ToHashSet().SetEquals(listNewPat.Concat(listExistingPat)) ? null : listDefNums;
		}

		///<summary>All appointment types with the window's two preferences. hashSetRecolored: the types whose appointments from today on take the new color, as the user
		///agreed.</summary>
		public static void SaveAppointmentTypes(List<AppointmentType> listNew,List<AppointmentType> listOld,bool isPromptShown,bool isWarningShown,
			IReadOnlyCollection<AppointmentType> listRecolored)
		{
			new ApiRowAdapter<AppointmentType>(ApiRowTables.Get(typeof(AppointmentType)),SetupListCalls.GetSession).Sync(listNew,listOld,
				new JsonObject { ["AppointmentTypeShowPrompt"]=isPromptShown,["AppointmentTypeShowWarning"]=isWarningShown },
				x => listRecolored.Contains(x) ? new JsonObject { ["UpdateFutureAppointmentColor"]=true } : null);
		}

		///<summary>Combine Operatories: every appointment of opNumsMerged goes to opNumInto, and they are hidden. isMoveAgreed: the user agreed that appointments move. Throws
		///ApiException when it is refused, for appointments in each other's way among others: nothing was changed then.</summary>
		public static void MergeOperatories(long opNumInto,IReadOnlyCollection<long> opNumsMerged,bool isMoveAgreed,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject { ["OperatoryNumInto"]=opNumInto,["OperatoryNums"]=AppointmentCalls.ToArray(opNumsMerged.Where(x => x>0 && x!=opNumInto).Distinct()) };
			if(isMoveAgreed) {
				body["Answers"]=new JsonObject { [AppointmentAnswer.AppointmentsMoved]=AppointmentAnswer.Yes };
			}
			Rows.ShownRecords.AddETags<OpenPmsDentalBusiness.Operatory>(body,ApiOperations.MergeOperatories,"operatory",opNumsMerged.Append(opNumInto));
			AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.MergeOperatories,body,funcAsk,what:"operatory",timeout:_timeoutTool);
		}

		///<summary>Update Provs on Future Appts, which the user agreed to: the appointments of the operatory from today on take the providers of its schedule. Returns those
		///that could not be updated: their own provider ends before them, or someone is working on the patient.</summary>
		public static List<long> UpdateProviders(long operatoryNum) {
			ApiOperation apiOperation=ApiOperations.UpdateOperatoryAppointmentProviders;
			JsonObject jsonObject=AppointmentCalls.Save<JsonObject>(new object(),apiOperation,
				new JsonObject { ["Answers"]=new JsonObject { [AppointmentAnswer.UpdateProviders]=AppointmentAnswer.Yes } },null,
				AppointmentCalls.Path("OperatoryNum",operatoryNum),what:"operatory",timeout:_timeoutTool).Value!;
			return AppointmentCalls.GetNums(jsonObject,"AptNumsSkipped",apiOperation.OperationId);
		}

		///<summary>The tools answer once they are done.</summary>
		private static readonly TimeSpan _timeoutTool=TimeSpan.FromMinutes(30);

		///<summary>Takes providers off the schedule from tomorrow on, as hiding one does. Appointments stay.</summary>
		public static void RemoveProvidersFromSchedule(IEnumerable<long> enumerableProvNums) {
			foreach(long[] arrayProvNums in enumerableProvNums.Where(x => x>0).Distinct().Chunk(1000)) {
				AppointmentCalls.Save<JsonObject>(new object(),ApiOperations.RemoveProvidersFromSchedule,new JsonObject { ["ProvNums"]=AppointmentCalls.ToArray(arrayProvNums) },
					what:"schedule");
			}
		}

		///<summary>Deletes an employee, taken off the appointments and the schedule first. Throws ApiException, status 409, with the program's words for one with clock events, time
		///adjustments or a user. The program reads employees from the database and so has no ETag of one: it is deleted as it is stored.</summary>
		public static void DeleteEmployee(long employeeNum) {
			AppointmentCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEmployee) { PathValues=AppointmentCalls.Path("EmployeeNum",employeeNum),IfMatch="*" });
		}

		public static ApiRowAdapter<AppointmentRule> Rules => new ApiRowAdapter<AppointmentRule>(ApiRowTables.Get<AppointmentRule>(),SetupListCalls.GetSession);
		#endregion Lists saved whole
	}
}
