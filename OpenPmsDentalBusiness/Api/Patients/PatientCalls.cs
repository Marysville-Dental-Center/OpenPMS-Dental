// MA-ROUTE-PAT (docs/specs/api-patients.md, section 7): what the saves of patients and families share: whether the area is switched on, the imports that
// still write the tables themselves, a save that sends only the columns that changed, and the calls that are one request.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>The patients area's calls, in the signed-in user's session, the one ApiRows uses. Each throws ApiException.</summary>
	public static class PatientCalls {
		///<summary>A change made between the read and the save is looked at again this many times.</summary>
		public const int READS_MAX=3;
		///<summary>The tools for all patients answer when they are done.</summary>
		public static readonly TimeSpan TimeoutMany=TimeSpan.FromMinutes(30);
		private static readonly Regex _regexMaskedSsn=new Regex(@"^x+.{0,4}$",RegexOptions.CultureInvariant);
		///<summary>Set while an import runs that the API has no operation for yet (KeepDirect), for its own thread and what it starts.</summary>
		private static readonly AsyncLocal<int> _asyncLocalKeptDirect=new AsyncLocal<int>();

		#region Whether the area is routed
		///<summary>Whether the business methods of the area go to the API. Throws when it cannot be used (ApiRouting.IsRouted).</summary>
		public static bool IsRouted() {
			return _asyncLocalKeptDirect.Value==0 && ApiRouting.IsRouted(ApiArea.Patients);
		}

		///<summary>Whether this build of the program writes the area's tables itself, answered without the API: for what is not a save (a read, a window
		///opened, a question asked), which must work while the API is away.</summary>
		public static bool IsDirect() {
			return _asyncLocalKeptDirect.Value>0 || (ApiRouting.FuncIsRoutedOverride!=null ? !ApiRouting.FuncIsRoutedOverride(ApiArea.Patients)
				: !ApiRouting.AreasInThisBuild.Contains(ApiArea.Patients));
		}

		///<summary>Inside KeepDirect.</summary>
		internal static bool IsKeptDirect => _asyncLocalKeptDirect.Value>0;

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API.</summary>
		public static void CheckDirect(string what) {
			if(!IsDirect()) {
				throw new InvalidOperationException(what+" is saved through an operation of its own, by the OpenPMS API.");
			}
		}

		///<summary>For what the specification has no operation for yet (docs/port-notes/MA-ROUTE-PAT.md, "Not routed"): until the result is disposed, the
		///area's tables are written directly, on this thread and in what it starts. Every use must be gone before the area is switched on.</summary>
		public static IDisposable KeepDirect() {
			_asyncLocalKeptDirect.Value++;
			return new KeptDirect();
		}

		private sealed class KeptDirect:IDisposable {
			private bool _isDisposed;

			public void Dispose() {
				if(!_isDisposed) {
					_isDisposed=true;
					_asyncLocalKeptDirect.Value--;
				}
			}
		}
		#endregion Whether the area is routed

		#region One request
		///<summary>An operation that takes no If-Match. nullField: a required field that is sent as null, which says none. isEachPressAnother: the same again means one step more, also after no answer came.</summary>
		public static T Post<T>(ApiOperation apiOperation,object? body=null,string pathName="",long key=0,TimeSpan? timeout=null,bool isBackground=false,
			string nullField="",bool isEachPressAnother=false) where T:class
		{
			ApiCall apiCall=new ApiCall(apiOperation) { Body=body,IsBackground=isBackground,NullFields=nullField=="" ? null : new[] { nullField } };
			if(pathName!="") {
				apiCall.PathValues=SetupListCalls.Path(pathName,key);
			}
			if(timeout!=null) {
				apiCall.Timeout=timeout;
			}
			if(isEachPressAnother) {
				return SetupListCalls.Send<T>(apiCall).Value!;
			}
			return KeptCreates.Send<T>(SetupListCalls.GetSession(),new object(),apiCall).Value!;//the same again as the next save after no answer came is done once, as InsuranceCalls.Post does it
		}

		///<summary>The same for a patient, whose number is in the path.</summary>
		public static T PostPat<T>(ApiOperation apiOperation,long patNum,object? body=null) where T:class {
			return Post<T>(apiOperation,body,"PatNum",patNum);
		}

		///<summary>An operation of a patient without an answer.</summary>
		public static void PostPat(ApiOperation apiOperation,long patNum) {
			PostPat<ApiEmpty>(apiOperation,patNum);
		}

		///<summary>context: what the program does when it writes the rows itself, for an operation that takes a Context; null when a person changes them in a window.</summary>
		public static ApiRowAdapter<T> Rows<T>(string? context=null) where T:TableBase {
			return new ApiRowAdapter<T>(ApiRowTables.Get<T>(),SetupListCalls.GetSession,
				string.IsNullOrEmpty(context) ? null : new[] { new KeyValuePair<string,string>("Context",context!) });
		}

		///<summary>What a list operation of a patient's rows answers (at most a page of them), for a row the program knows only by its patient.</summary>
		public static List<T> ListOf<T>(ApiOperation apiOperation,long patNum) where T:TableBase {
			ApiCall apiCall=new ApiCall(apiOperation) { Query=new[] { new KeyValuePair<string,string>("PatNum",patNum.ToString(System.Globalization.CultureInfo.InvariantCulture)) } };
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(apiCall).Value!;
			if(!(jsonObject["Items"] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			return jsonArray.Select(x => (T)ApiRowValues.FromJson(ApiRowTables.Get<T>(),x!.AsObject(),apiOperation.OperationId)).ToList();
		}
		#endregion One request

		#region Only the columns that changed
		///<summary>The columns of a row that a save would write and that differ from the row as it was loaded. A column the update does not take is refused: the
		///program's own update would have written it, so it must not be dropped in silence.</summary>
		public static List<ApiRowField> GetChanged(ApiRowTable apiRowTable,TableBase rowNew,TableBase rowOld) {
			List<ApiRowField> listChanged=apiRowTable.Fields.Where(x => x.Column.Name!=apiRowTable.Key && !x.IsStamp && !x.IsExcludedFromUpdate && !IsNamedMeanwhile(x,rowOld)
				&& ApiRowValues.IsChanged(x,rowNew,rowOld)).ToList();
			List<string> listNotTaken=listChanged.Where(x => !x.Column.Uses.HasFlag(ApiRowUse.Update)).Select(x => x.Column.Name)
				.Concat(apiRowTable.FieldsNotServed.Where(x => !Equals(ToComparable(x.GetValue(rowNew)),ToComparable(x.GetValue(rowOld)))).Select(x => x.Column.Name)).ToList();
			if(listNotTaken.Count>0) {
				throw new InvalidOperationException(apiRowTable.TypeRow.Name+": the OpenPMS API's update does not take the changed "+string.Join(", ",listNotTaken)+".");
			}
			return listChanged;
		}

		///<summary>The first use of a chart's image folder names it (PatientSaves.EnsureImageFolder) and puts the name into the window's own patient, whose copy from
		///before has none: that is no change of the window's.</summary>
		private static bool IsNamedMeanwhile(ApiRowField apiRowField,TableBase rowOld) {
			return apiRowField.Column.Name==nameof(Patient.ImageFolder) && rowOld is Patient patientOld && string.IsNullOrEmpty(patientOld.ImageFolder);
		}

		private static object ToComparable(object? value) {
			return value??"";
		}

		///<summary>Saves the changed columns of one row, whatever another window or computer changed in its other columns meanwhile. A changed column that someone
		///else changed too is refused (ApiPreconditionFailedException), and one that already is as it is to be is not sent. extra is sent beside the columns,
		///and without any when it is a change itself (isExtraAChange).
		///Returns the answer, or null when nothing was sent.</summary>
		public static JsonObject? SaveChanged(ApiRowTable apiRowTable,TableBase rowNew,IReadOnlyList<ApiRowField> listChanged,TableBase rowOld,string what,
			JsonObject? extra=null,bool isExtraAChange=false)
		{
			if(listChanged.Count==0 && !isExtraAChange) {
				return null;
			}
			Dictionary<string,long> dictPath=SetupListCalls.Path(apiRowTable.Key,(long)apiRowTable.FieldKey.GetValue(rowNew)!);
			for(int i=1;true;i++) {
				ApiResponse<JsonObject> apiResponse=Read(apiRowTable.Get!,dictPath);
				List<ApiRowField> listToSend=GetToSend(apiRowTable,rowNew,rowOld,listChanged,apiResponse.Value!,apiRowTable.Get!.OperationId,what,apiRowTable.Update!);
				if(listToSend.Count==0 && !isExtraAChange) {
					return null;//Saved already: this save was sent before and its answer was lost.
				}
				JsonObject jsonObjectBody=ToBody(apiRowTable,rowNew,listToSend);
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in extra??new JsonObject()) {
					jsonObjectBody[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				try {
					return SetupListCalls.Send<JsonObject>(new ApiCall(apiRowTable.Update!) { PathValues=dictPath,Body=jsonObjectBody,IfMatch=apiResponse.ETag }).Value;
				}
				catch(ApiPreconditionFailedException ex) {
					if(i>=READS_MAX) {
						throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
					}
					//Changed between the read and the save: read again, which tells whether it was one of ours.
				}
			}
		}

		public static ApiResponse<JsonObject> Read(ApiOperation apiOperation,IReadOnlyDictionary<string,long> dictPath) {
			ApiResponse<JsonObject> apiResponse=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=dictPath });
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
		}

		///<summary>Those of the changed columns that the API does not have as they are to be. Throws when it no longer has one as the program loaded it.</summary>
		public static List<ApiRowField> GetToSend(ApiRowTable apiRowTable,TableBase rowNew,TableBase rowOld,IEnumerable<ApiRowField> enumerableChanged,JsonObject jsonObjectStored,
			string operationIdRead,string what,ApiOperation apiOperationSave)
		{
			List<ApiRowField> listToSend=new List<ApiRowField>();
			List<string> listElsewhere=new List<string>();
			foreach(ApiRowField apiRowField in enumerableChanged) {
				if(IsWithheld(apiRowField,jsonObjectStored)) {//Not known here, so the API alone can tell.
					listToSend.Add(apiRowField);
					continue;
				}
				object? valueStored=ApiRowValues.FromAnswer(apiRowField,jsonObjectStored,operationIdRead);
				if(ApiRowValues.AreEqual(apiRowField,valueStored,ApiRowValues.FromField(apiRowField,rowNew))) {
					continue;
				}
				if(!ApiRowValues.AreEqual(apiRowField,valueStored,ApiRowValues.FromField(apiRowField,rowOld))) {
					listElsewhere.Add(apiRowField.Column.Name);
				}
				listToSend.Add(apiRowField);
			}
			if(listElsewhere.Count>0) {
				throw MakeChangedElsewhere(apiOperationSave,what,listElsewhere);
			}
			return listToSend;
		}

		///<summary>A column that is left out of the answer, or a Social Security number that is masked in it.</summary>
		private static bool IsWithheld(ApiRowField apiRowField,JsonObject jsonObjectStored) {
			return ApiLeftOut.IsLeftOut(apiRowField,jsonObjectStored) || (apiRowField.Column.Name==nameof(Patient.SSN) && jsonObjectStored[nameof(Patient.SSN)] is JsonValue jsonValue
				&& jsonValue.TryGetValue(out string? ssn) && IsSsnMask(ssn));
		}

		///<summary>Whether this is a number as the API masks it (xxxxx1234), for a user who may not see it.</summary>
		public static bool IsSsnMask(string? ssn) {
			return !string.IsNullOrEmpty(ssn) && _regexMaskedSsn.IsMatch(ssn);
		}

		public static JsonObject ToBody(ApiRowTable apiRowTable,TableBase row,IEnumerable<ApiRowField> enumerableFields) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in enumerableFields) {
				jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(apiRowTable,apiRowField,row);
			}
			return jsonObject;
		}

		///<summary>Someone else changed what the window changed: refused as the API's own 412 is, with nothing sent, and with the names of the fields when it is
		///known which (never their values).</summary>
		public static ApiPreconditionFailedException MakeChangedElsewhere(ApiOperation apiOperation,string what,IReadOnlyCollection<string> listFields) {
			string message="This "+what+" was changed on another computer ("+string.Join(", ",listFields.Select(ToWords))+"). Close it and open it again to see the change.";
			ApiPreconditionFailedException apiPreconditionFailedException
				=ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,"changed_elsewhere","",message);
			ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			return apiPreconditionFailedException;
		}

		private static string ToWords(string column) {
			return _dictFieldWords.TryGetValue(column,out string? words) ? words : Regex.Replace(column,"(?<=[a-z])(?=[A-Z])"," ").ToLowerInvariant();
		}

		private static readonly Dictionary<string,string> _dictFieldWords=new Dictionary<string,string>(StringComparer.Ordinal) {
			["LName"]="last name",["FName"]="first name",["MiddleI"]="middle initial",["Preferred"]="preferred name",["PatStatus"]="status",["Birthdate"]="birth date",
			["SSN"]="Social Security number",["Address2"]="address 2",["HmPhone"]="home phone",["WkPhone"]="work phone",["WirelessPhone"]="wireless phone",["Email"]="e-mail",
			["TxtMsgOk"]="text OK",["AddrNote"]="address and phone notes",["PriProv"]="primary provider",["SecProv"]="secondary provider",["FeeSched"]="fee schedule",
			["ClinicNum"]="clinic",["SiteNum"]="site",["ResponsParty"]="responsible party",["MedicaidID"]="Medicaid ID",["EmployerNum"]="employer",
			["ICEName"]="emergency contact",["ICEPhone"]="emergency phone",["ApptModNote"]="appointment note",["FamFinUrgNote"]="family urgent financial note",
			["FamFinancial"]="family financial note",["MedUrgNote"]="urgent medical note",
		};
		#endregion Only the columns that changed

		#region Refusals
		///<summary>The program's exception for the e-mail rule (409 email_taken), which its callers know; any other refusal stays what it is.</summary>
		public static T WithEmailRule<T>(string? email,long patNum,Func<T> funcSave) {
			try {
				return funcSave();
			}
			catch(ApiException ex) when(ex.Code=="email_taken") {
				throw PatientEmailRule.MakeException(email,patNum,ex);
			}
		}
		#endregion Refusals
	}
}
