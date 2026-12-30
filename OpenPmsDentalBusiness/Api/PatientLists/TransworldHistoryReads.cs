// READS-RECALLS, section 8 (docs/port-notes/READS-RECALLS.md): the window with the messages to the collection agency Transworld, read through the OpenPMS API: the rows of the days and filters chosen, and one row's
// message when it is chosen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientLists {
	///<summary>The rows, and what the window shows beside them. RawMsgText, TransJson and FKey are not in the rows (null, null, 0): a row's message is read by TransworldHistoryReads.GetMessage.</summary>
	public sealed class TransworldHistoryData {
		private readonly Dictionary<long,string> _dictNames=new Dictionary<long,string>();
		public List<TsiTransLog> ListTsiTransLogs { get; }=new List<TsiTransLog>();
		///<summary>Under which anything was ever sent.</summary>
		public List<string> ListClientIds { get; }

		///<summary>Throws ApiException for an answer that cannot be used.</summary>
		public TransworldHistoryData(JsonObject jsonObject) {
			string operationId=ApiOperations.ListTransworldHistory.OperationId;
			SystemTransworldHistory systemTransworldHistory;
			try {
				systemTransworldHistory=jsonObject.Deserialize<SystemTransworldHistory>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"a part");//the reason could quote a value
			}
			ListClientIds=systemTransworldHistory.ClientIds.Distinct().ToList();//each page has them
			foreach(SystemTransworldHistoryRow row in systemTransworldHistory.Items.DistinctBy(x => x.TsiTransLogNum)) {//one that moved between two pages is there twice
				ListTsiTransLogs.Add(new TsiTransLog { TsiTransLogNum=row.TsiTransLogNum,PatNum=row.PatNum,ClinicNum=row.ClinicNum??0,UserNum=row.UserNum??0,TransDateTime=PracticeClock.FromApi(row.TransDateTime),
					TransType=SetupListCalls.ToEnum<TsiTransType>(row.TransType,operationId,nameof(row.TransType)),ServiceType=SetupListCalls.ToEnum<TsiServiceType>(row.ServiceType,operationId,nameof(row.ServiceType)),
					ServiceCode=SetupListCalls.ToEnum<TsiServiceCode>(row.ServiceCode,operationId,nameof(row.ServiceCode)),FKeyType=SetupListCalls.ToEnum<TsiFKeyType>(row.FKeyType,operationId,nameof(row.FKeyType)),
					ClientId=row.ClientId,TransAmt=(double)row.TransAmt,AccountBalance=(double)row.AccountBalance,AggTransLogNum=row.AggTransLogNum??0 });
				if(row.PatientName!=null) {
					_dictNames[row.PatNum]=Patients.GetNameLF(row.PatientName.LName,row.PatientName.FName,row.PatientName.Preferred,row.PatientName.MiddleI);
				}
			}
		}

		///<summary>Empty for a patient who is gone.</summary>
		public string GetName(long patNum) {
			return _dictNames.TryGetValue(patNum,out string? name) ? name : "";
		}
	}

	public static class TransworldHistoryReads {
		///<summary>What stands in place of a value that this user may not see.</summary>
		private const string MASK="xxxxxxxx";
		///<summary>As the program's boxes have the first day.</summary>
		private static readonly DateTime _dateFirst=new DateTime(1880,1,1);

		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Patients);
		}

		///<summary>listClinicNums: null for all that the user may see. patNumFamily: 0 for every family. The other lists: empty for all.</summary>
		public static ApiListQuestion Ask(DateTime dateFrom,DateTime dateTo,List<long>? listClinicNums,long patNumFamily,List<string> listClientIds,List<TsiTransType> listTsiTransTypes,List<string> listAccountStatuses) {
			string ToText(DateTime date) => (date<_dateFirst ? _dateFirst : date).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			return new ApiListQuestion(ApiOperations.ListTransworldHistory,new (string,string?)[] {
				("DateFrom",ToText(dateFrom)),
				("DateTo",ToText(dateTo)),
				("ClinicNums",listClinicNums==null ? "" : string.Join(",",listClinicNums.OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)))),
				("FamilyOf",patNumFamily==0 ? "" : patNumFamily.ToString(CultureInfo.InvariantCulture)),
				("ClientIds",string.Join(",",listClientIds)),
				("TransTypes",string.Join(",",listTsiTransTypes)),
				("AccountStatuses",string.Join(",",listAccountStatuses)),
			});
		}

		///<summary>The line as it went to the agency, its fields divided by |, with a mask for what this user may not see. A row that was only kept from being sent has none: then the program's own words for it.
		///Waits. Throws ApiException.</summary>
		public static string GetMessage(TsiTransLog tsiTransLog) {
			SystemTransworldMessage systemTransworldMessage=SetupListCalls.Send<SystemTransworldMessage>(new ApiCall(ApiOperations.GetTransworldMessage) {
				PathValues=new Dictionary<string,long> { [nameof(TsiTransLog.TsiTransLogNum)]=tsiTransLog.TsiTransLogNum } }).Value!;
			if(systemTransworldMessage.Fields.Count==0) {
				return TsiTransLogs.GetTextNotSent(tsiTransLog.TransType,tsiTransLog.FKeyType);
			}
			return string.Join("|",systemTransworldMessage.Fields.Select(x => x.IsHidden ? MASK : x.Value??""));
		}
	}
}
