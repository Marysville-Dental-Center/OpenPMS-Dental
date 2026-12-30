// READS-APPT (docs/port-notes/READS-APPT.md, part 7 e): the search for an opening through the OpenPMS API, by the rules of ApptSearch (tests/P262ApptTests/OpeningCases.json). The service ends a long search
// after some seconds and says how far it came; this goes on from there until there are enough days, the last day was looked at, or the user stops it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>One question of one of the two windows, and what was found so far. Run is for a background thread; the rest can be read meanwhile.</summary>
	public sealed class AppointmentOpeningFinder {
		///<summary>The API refuses more days in one question.</summary>
		public const int DAYS_MAX=1100;
		private readonly List<ScheduleOpening> _listScheduleOpenings=new List<ScheduleOpening>();
		public long AptNum { get; }
		///<summary>Both days count.</summary>
		public DateTime DateFrom { get; }
		public DateTime DateTo { get; }
		///<summary>In the order in which they are preferred.</summary>
		public List<long> ListProvNums { get; set; }=new List<long>();
		public List<long> ListBlockoutTypes { get; set; }=new List<long>();
		///<summary>In the blockouts that the appointment's own type is meant for, in place of ListBlockoutTypes: one opening for a day, which names no type.</summary>
		public bool IsByAppointmentType { get; set; }
		public bool IsForRecall { get; set; }
		///<summary>Null where the practice has no clinics, and with a view.</summary>
		public List<long>? ListClinicNums { get; set; }
		public long ApptViewNum { get; set; }
		///<summary>Zero: any time.</summary>
		public TimeSpan StartsAfter { get; set; }
		public TimeSpan StartsBefore { get; set; }
		///<summary>Days with an opening, not rows.</summary>
		public int DaysWanted { get; set; }=15;

		public AppointmentOpeningFinder(long aptNum,DateTime dateFrom,DateTime dateTo) {
			AptNum=aptNum;
			DateFrom=dateFrom.Date;
			DateTo=dateTo.Date;
		}

		///<summary>By day and time.</summary>
		public List<ScheduleOpening> GetFound() {
			lock(_listScheduleOpenings) {
				return _listScheduleOpenings.ToList();
			}
		}

		///<summary>Returns when the search is at its end, or was stopped. Throws ApiException when there is no answer; what was found before stays.</summary>
		public void Run(CancellationToken cancellationToken) {
			DateTime dateNext=DateFrom;
			while(dateNext<=DateTo && !cancellationToken.IsCancellationRequested) {
				int daysLeft=DaysWanted-GetFound().Select(x => x.DateTimeAvail.Date).Distinct().Count();
				if(daysLeft<=0) {
					return;
				}
				DateTime dateLast=dateNext.AddDays(DAYS_MAX)<DateTo ? dateNext.AddDays(DAYS_MAX) : DateTo;
				JsonObject jsonObject;
				try {
					jsonObject=AppointmentCalls.Send<JsonObject>(new ApiCall(ApiOperations.SearchAppointmentOpenings) { Body=MakeBody(dateNext,dateLast,daysLeft),CancellationToken=cancellationToken }).Value!;
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
					return;
				}
				DateTime dateSearchedTo=Take(jsonObject);
				if(dateSearchedTo<dateNext) {//it would never end
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchAppointmentOpenings.OperationId,"DateSearchedTo");
				}
				bool hasMore=jsonObject["HasMore"] is JsonValue jsonValue && jsonValue.TryGetValue(out bool isMore) && isMore;
				dateNext=(hasMore ? dateSearchedTo : dateLast).AddDays(1);
			}
		}

		private JsonObject MakeBody(DateTime dateFrom,DateTime dateTo,int daysWanted) {
			JsonObject body=new JsonObject { ["AptNum"]=AptNum,["DateFrom"]=AppointmentCalls.ToDate(dateFrom),["DateTo"]=AppointmentCalls.ToDate(dateTo),["MaxResults"]=daysWanted };
			if(ListProvNums.Count>0) {
				body["ProvNums"]=AppointmentCalls.ToArray(ListProvNums.Distinct());
			}
			if(IsByAppointmentType) {
				body["ByAppointmentType"]=true;
			}
			else if(ListBlockoutTypes.Count>0) {
				body["BlockoutTypes"]=AppointmentCalls.ToArray(ListBlockoutTypes.Distinct());
			}
			if(IsForRecall) {
				body["ForRecall"]=true;
			}
			if(ApptViewNum>0) {
				body["ApptViewNum"]=ApptViewNum;
			}
			else if(ListClinicNums!=null) {
				body["ClinicNums"]=AppointmentCalls.ToArray(ListClinicNums.Distinct());
			}
			if(StartsAfter>TimeSpan.Zero) {
				body["StartsAfter"]=StartsAfter.ToString("hh\\:mm",CultureInfo.InvariantCulture);
			}
			if(StartsBefore>TimeSpan.Zero) {
				body["StartsBefore"]=StartsBefore.ToString("hh\\:mm",CultureInfo.InvariantCulture);
			}
			return body;
		}

		///<summary>Adds the rows. Returns the last day that was looked at.</summary>
		private DateTime Take(JsonObject jsonObject) {
			ApiException Invalid(string name) => ApiRowValues.MakeInvalidAnswer(ApiOperations.SearchAppointmentOpenings.OperationId,name);
			if(!(jsonObject["Items"] is JsonArray jsonArray)) {
				throw Invalid("Items");
			}
			List<ScheduleOpening> listScheduleOpenings=jsonArray.Select(x => {
				JsonObject jsonObjectRow=x as JsonObject??throw Invalid("Items");
				return new ScheduleOpening {
					DateTimeAvail=jsonObjectRow["DateTimeAvail"] is JsonValue jsonValue && jsonValue.TryGetValue(out DateTimeOffset dateTimeOffset) ? PracticeClock.FromApi(dateTimeOffset) : throw Invalid("DateTimeAvail"),
					ProvNum=SetupListsApi.GetLong(jsonObjectRow["ProvNum"]),OpNum=SetupListsApi.GetLong(jsonObjectRow["OperatoryNum"]),BlockoutDefNum=SetupListsApi.GetLong(jsonObjectRow["BlockoutType"]) };
			}).ToList();
			if(jsonObject["DateSearchedTo"]?.GetValueKind()!=JsonValueKind.String
				|| !DateTime.TryParseExact(jsonObject["DateSearchedTo"]!.GetValue<string>(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateSearchedTo))
			{
				throw Invalid("DateSearchedTo");
			}
			lock(_listScheduleOpenings) {
				_listScheduleOpenings.AddRange(listScheduleOpenings);
			}
			return dateSearchedTo;
		}
	}
}
