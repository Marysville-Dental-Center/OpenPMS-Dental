// A save of what a window changed, and of nothing else: the fields that differ from the window's last reading go to the OpenPMS API, unless somebody else changed one of the same fields since. What they changed
// beside them stays, and does not stop the save (docs/port-notes/LOST-CHANGES.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>Somebody else changed a field that this save changes too, since the window read it: nothing was sent.</summary>
	public sealed class ApiFieldsChangedException:ApiPreconditionFailedException {
		private readonly Action _actionAccept;
		///<summary>The fields, by the names of the request, with what is stored now. For the window only: a value never goes into a log.</summary>
		public IReadOnlyList<KeyValuePair<string,JsonNode?>> Stored { get; }

		///<summary>actionAccept: takes what is stored now into the row that the save compares with.</summary>
		public ApiFieldsChangedException(ApiOperation apiOperation,string what,IReadOnlyList<KeyValuePair<string,JsonNode?>> listStored,Action actionAccept)
			:base(apiOperation.OperationId,"changed_elsewhere","",what)
		{
			Stored=listStored;
			_actionAccept=actionAccept;
			ApiLog.Write(ToLogLine()+" "+string.Join(",",listStored.Select(x => x.Key)));
		}

		///<summary>The user has seen what is stored now: the same save again writes over it.</summary>
		public void Accept() {
			_actionAccept();
		}
	}

	public static class ChangedFields {
		private const int _countReadsMax=3;

		///<summary>Sends what differs between row and rowOld, the window's last reading. rowOld then has what is stored in those fields, so that the window's next save goes on from there. Returns the stored
		///row; null when nothing differed: nothing is sent then. funcToBody: the row as the request has it, funcToCompared: the same where two values mean one thing. extra goes beside the fields, also without
		///any. Throws ApiFieldsChangedException when one of these fields is stored as neither of the two.</summary>
		public static T? Save<T>(T row,T rowOld,string what,ApiOperation apiOperation,Func<T,JsonObject> funcToBody,Func<(T row,string eTag)> funcRead,Func<JsonObject,string,T> funcSend,
			Func<T,JsonObject>? funcToCompared=null,JsonObject? extra=null) where T:TableBase
		{
			funcToCompared??=funcToBody;
			JsonObject body=funcToBody(row);
			JsonObject compared=funcToCompared(row);
			JsonObject comparedOld=funcToCompared(rowOld);
			List<string> listChanged=compared.Select(x => x.Key).Where(x => !IsSame(compared[x],comparedOld[x])).ToList();
			if(listChanged.Count==0 && extra==null) {
				return null;
			}
			for(int i=1;;i++) {
				(T rowStored,string eTag)=funcRead();
				JsonObject comparedStored=funcToCompared(rowStored);
				List<string> listElsewhere=listChanged.FindAll(x => !IsSame(comparedStored[x],comparedOld[x]) && !IsSame(comparedStored[x],compared[x]));
				if(listElsewhere.Count>0) {
					throw new ApiFieldsChangedException(apiOperation,what,listElsewhere.ConvertAll(x => KeyValuePair.Create(x,comparedStored[x]?.DeepClone())),
						() => TakeFields(listElsewhere,rowStored,rowOld));
				}
				JsonObject bodySent=extra?.DeepClone().AsObject()??new JsonObject();
				foreach(string name in listChanged.Where(x => !IsSame(comparedStored[x],compared[x]))) {
					bodySent[name]=body[name]?.DeepClone();
				}
				if(bodySent.Count==0) {//stored already: the answer of the try before was lost, or somebody else entered the same
					TakeFields(listChanged,rowStored,rowOld);
					return rowStored;
				}
				try {
					T rowSaved=funcSend(bodySent,eTag);
					TakeFields(listChanged,rowSaved,rowOld);
					return rowSaved;
				}
				catch(ApiPreconditionFailedException) when(i<_countReadsMax) {
					//Changed between the read and the save: read again, which tells whether it was one of these fields.
				}
				catch(ApiPreconditionFailedException ex) {
					throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,what);
				}
			}
		}

		///<summary>The same for a plain row, by its own read and update.</summary>
		public static T? SaveRow<T>(T row,T rowOld,string what) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			List<ApiRowField> listFields=apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update) && x.Column.Name!=apiRowTable.Key && !x.IsStamp && !x.IsExcludedFromUpdate).ToList();
			Dictionary<string,long> dictPath=SetupListCalls.Path(apiRowTable.Key,(long)apiRowTable.FieldKey.GetValue(rowOld)!);
			return Save(row,rowOld,what,apiRowTable.Update!,x => PatientCalls.ToBody(apiRowTable,x,listFields),() => {
				ApiResponse<JsonObject> apiResponse=PatientCalls.Read(apiRowTable.Get!,dictPath);
				return ((T)ApiRowValues.FromJson(apiRowTable,apiResponse.Value!,apiRowTable.Get!.OperationId),apiResponse.ETag);
			},(body,eTag) => (T)ApiRowValues.FromJson(apiRowTable,SetupListCalls.Send<JsonObject>(new ApiCall(apiRowTable.Update!) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!,
				apiRowTable.Update!.OperationId));
		}

		///<summary>A text box writes a text back with line ends of its own, which is no change.</summary>
		public static bool IsSame(JsonNode? jsonNode1,JsonNode? jsonNode2) {
			return ToText(jsonNode1)==ToText(jsonNode2);
		}

		private static string ToText(JsonNode? jsonNode) {
			return jsonNode==null ? "null" : jsonNode.ToJsonString().Replace("\\r\\n","\\n",StringComparison.Ordinal);
		}

		///<summary>By the names of the request, which are those of the columns (Mode is Mode_).</summary>
		private static void TakeFields<T>(List<string> listNames,T rowFrom,T rowTo) where T:TableBase {
			foreach(string name in listNames) {
				FieldInfo fieldInfo=typeof(T).GetField(name)??typeof(T).GetField(name+"_")??throw new InvalidOperationException(typeof(T).Name+" has no column "+name+".");
				fieldInfo.SetValue(rowTo,fieldInfo.GetValue(rowFrom));
			}
		}
	}
}
