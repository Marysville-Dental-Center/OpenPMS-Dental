// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain reads of the tables as the OpenPMS API answers them, made from the rows of the scratch database that a test is connected to: a row by its key,
// a list by its filters, and a patient's family. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Rows;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	public static class FakeDatabaseRows {
		private static readonly ApiRowTable _tablePatient=ApiRowTables.Get(typeof(DbPatient));

		///<summary>path without /api/v1, method GET. Null for anything but a plain read, and when the program is connected to no database now: a test without one gives its rows itself (FakeRowsApi).</summary>
		public static JsonObject? AnswerFromProgramDatabase(string path,Dictionary<string,string> dictQuery) {
			if(!IsPlain(path) || string.IsNullOrEmpty(DataConnection.GetDatabaseName())) {
				return null;
			}
			using MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply(DataConnection.GetCurrentConnectionString()));
			try {
				mySqlConnection.Open();
				return Answer(mySqlConnection,path,dictQuery,_ => true);
			}
			catch(MySqlException) {//dropped, with the tests of the class that it belonged to, or never filled
				return null;
			}
		}

		///<summary>Null for anything but a plain read; a problem (with "code") when there is no such row. funcHasRight: whether who asks has the right of this name.</summary>
		public static JsonObject? Answer(MySqlConnection mySqlConnection,string path,Dictionary<string,string> dictQuery,Func<string,bool> funcHasRight) {
			string[] arrayParts=path.Trim('/').Split('/');
			ApiRowTable? apiRowTable=FindTable(arrayParts[0]);
			if(!IsPlain(path) || apiRowTable==null) {
				return null;
			}
			if(arrayParts.Length==3) {
				return arrayParts[2]=="MergedInto" ? MakeMergedInto(mySqlConnection,ToKey(arrayParts[1])) : MakeFamily(mySqlConnection,ToKey(arrayParts[1]),funcHasRight);
			}
			if(arrayParts.Length==1) {
				return MakeList(mySqlConnection,apiRowTable,dictQuery,funcHasRight);
			}
			TableBase? row=GetRows(mySqlConnection,apiRowTable,"SELECT * FROM "+apiRowTable.TableName+" WHERE "+apiRowTable.Key+"="+ToKey(arrayParts[1])).FirstOrDefault();
			return row==null ? MakeGone() : ToJson(mySqlConnection,apiRowTable,row,funcHasRight);
		}

		private static bool IsPlain(string path) {
			string[] arrayParts=path.Trim('/').Split('/');
			ApiRowTable? apiRowTable=FindTable(arrayParts[0]);
			if(apiRowTable==null) {
				return false;
			}
			if(arrayParts.Length==1) {
				return apiRowTable.List!=null;
			}
			return long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long _)
				&& (arrayParts.Length==2 ? apiRowTable.Get!=null : arrayParts.Length==3 && apiRowTable==_tablePatient && (arrayParts[2]=="Family" || arrayParts[2]=="MergedInto"));
		}

		private static ApiRowTable? FindTable(string collection) {
			return ApiRowTables.All.FirstOrDefault(x => x.Collection=="/"+collection);
		}

		private static long ToKey(string text) {
			return long.Parse(text,NumberStyles.None,CultureInfo.InvariantCulture);
		}

		///<summary>Merged, and nobody was merged into the patient later; to whom staff can switch.</summary>
		private static JsonObject MakeMergedInto(MySqlConnection mySqlConnection,long patNum) {
			string link="LinkType="+(int)PatientLinkType.Merge+" AND ";
			bool isMerged=GetRows(mySqlConnection,_tablePatient,"SELECT * FROM patient WHERE PatNum="+patNum+" AND EXISTS (SELECT * FROM patientlink WHERE "+link+"PatNumFrom="+patNum
				+") AND NOT EXISTS (SELECT * FROM patientlink WHERE "+link+"PatNumTo="+patNum+" AND DateTimeLink>(SELECT MAX(DateTimeLink) FROM patientlink WHERE "+link+"PatNumFrom="+patNum+"))").Count>0;
			List<DbPatient> listInto=!isMerged ? new List<DbPatient>() : GetRows(mySqlConnection,_tablePatient,"SELECT * FROM patient WHERE PatStatus IN ("+(int)PatientStatus.Patient+","+(int)PatientStatus.Inactive+") AND PatNum!="+patNum
				+" AND PatNum IN (SELECT PatNumTo FROM patientlink WHERE "+link+"PatNumFrom="+patNum+") ORDER BY PatNum").Cast<DbPatient>().ToList();
			return new JsonObject { ["PatNum"]=patNum,["IsMerged"]=isMerged,["Into"]=new JsonArray(listInto.Select(x => (JsonNode?)new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["MiddleI"]=x.MiddleI,
				["Preferred"]=x.Preferred }).ToArray()) };
		}

		///<summary>As the specification says: the guarantor first, the others by age.</summary>
		private static JsonObject MakeFamily(MySqlConnection mySqlConnection,long patNum,Func<string,bool> funcHasRight) {
			List<DbPatient> listPatients=GetRows(mySqlConnection,_tablePatient,"SELECT family.* FROM patient INNER JOIN patient family ON family.Guarantor=patient.Guarantor WHERE patient.PatNum="+patNum
				+" AND patient.PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY family.PatNum!=family.Guarantor,family.Birthdate,family.PatNum").Cast<DbPatient>().ToList();
			if(listPatients.Count==0) {
				return MakeGone();
			}
			return new JsonObject { ["Guarantor"]=listPatients[0].Guarantor,["SuperFamily"]=listPatients[0].SuperFamily==0 ? null : JsonValue.Create(listPatients[0].SuperFamily),
				["Members"]=new JsonArray(listPatients.Select(x => (JsonNode?)ToJson(mySqlConnection,_tablePatient,x,funcHasRight)).ToArray()) };
		}

		///<summary>By the filters that the reads use: a column, or many values of one (PatNums). The patients' list has no deleted ones unless they are asked for by their status.</summary>
		private static JsonObject MakeList(MySqlConnection mySqlConnection,ApiRowTable apiRowTable,Dictionary<string,string> dictQuery,Func<string,bool> funcHasRight) {
			string where=string.Concat(dictQuery.Where(x => x.Key!="Limit" && x.Key!="Offset").Select(x => " AND "+(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.Procedure) && x.Key=="AptNums"
				? "(AptNum IN ("+string.Join(",",x.Value.Split(',').Select(ToKey))+") OR PlannedAptNum IN ("+string.Join(",",x.Value.Split(',').Select(ToKey))+"))"//attached or planned
				: FindSheetsOfImage(apiRowTable,x.Key,x.Value) is string sheets ? sheets
				: FindCanadianRequests(apiRowTable,x.Key,x.Value) is string carriers ? carriers
				: TableColumns.GetField(apiRowTable.TypeRow,x.Key)?.FieldType==typeof(string) ? x.Key+"='"+MySqlConnector.MySqlHelper.EscapeString(x.Value)+"'"//UcumCode
				: FindDayColumn(apiRowTable,x.Key) is ApiRowColumn apiRowColumn
				? "DATE("+apiRowColumn.Name+")"+(IsFrom(x.Key) ? ">=" : "<=")+"'"+DateTime.Parse(x.Value,CultureInfo.InvariantCulture).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"'"
				: GetColumn(apiRowTable,x.Key)+" IN ("+string.Join(",",x.Value.Split(',').Select(y => ToNumber(apiRowTable,x.Key,y)))+")")));
			if(apiRowTable==_tablePatient && !dictQuery.ContainsKey(nameof(DbPatient.PatStatus))) {
				where+=" AND PatStatus!="+(int)PatientStatus.Deleted;
			}
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 1000;
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			List<TableBase> listRows=GetRows(mySqlConnection,apiRowTable,"SELECT * FROM "+apiRowTable.TableName+" WHERE TRUE"+where+" ORDER BY "+apiRowTable.Key+" LIMIT "+(limit+1)+" OFFSET "+offset);
			return new JsonObject { ["Items"]=new JsonArray(listRows.Take(limit).Select(x => (JsonNode?)ToJson(mySqlConnection,apiRowTable,x,funcHasRight)).ToArray()),
				["Next"]=listRows.Count>limit ? "/api/v1"+apiRowTable.Collection+"?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}

		///<summary>The sheets that an image or a mount stands on, and a referral letter whose document it is. Null for another filter.</summary>
		private static string? FindSheetsOfImage(ApiRowTable apiRowTable,string filter,string value) {
			if(apiRowTable.TypeRow!=typeof(OpenPmsDentalBusiness.Sheet) || (filter!="ImageDocNum" && filter!="ImageMountNum")) {
				return null;
			}
			string key=ToKey(value).ToString();
			string fields="SheetNum IN (SELECT SheetNum FROM sheetfield WHERE FieldType="+(int)SheetFieldType.PatImage+" AND FieldValue='"+(filter=="ImageMountNum" ? "MountNum:" : "")+key+"')";
			return filter=="ImageMountNum" ? fields : "("+fields+" OR (SheetType="+(int)SheetTypeEnum.ReferralLetter+" AND DocNum="+key+"))";
		}

		///<summary>WithCanadianRequests: the CDAnet carriers that a request went to before, whatever came back; an answer of theirs alone is no request. Null for another filter.</summary>
		private static string? FindCanadianRequests(ApiRowTable apiRowTable,string filter,string value) {
			if(apiRowTable.TypeRow!=typeof(OpenPmsDentalBusiness.Carrier) || filter!="WithCanadianRequests") {
				return null;
			}
			if(!bool.Parse(value)) {
				return "TRUE";
			}
			EtransType[] arrayRequests=new[] { EtransType.Claim_CA,EtransType.Eligibility_CA,EtransType.ClaimReversal_CA,EtransType.Predeterm_CA,EtransType.RequestOutstand_CA,EtransType.RequestSumm_CA,EtransType.RequestPay_CA,
				EtransType.ClaimCOB_CA,EtransType.Claim_Ramq,EtransType.Attachment_CA };
			return "(IsCDA=1 AND CarrierNum IN (SELECT CarrierNum FROM etrans WHERE Etype IN ("+string.Join(",",arrayRequests.Select(x => (int)x))+")))";
		}

		///<summary>ProcDateFrom and ProcDateTo, an appointment's and a schedule's DateStart and DateEnd: from a day on and up to one, both with it. Null for another filter.</summary>
		internal static ApiRowColumn? FindDayColumn(ApiRowTable apiRowTable,string filter) {
			if(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.Appointment) && (filter=="DateStart" || filter=="DateEnd")) {
				return apiRowTable.Columns.First(x => x.Name=="AptDateTime");
			}
			if(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.Schedule) && (filter=="DateStart" || filter=="DateEnd")) {
				return apiRowTable.Columns.First(x => x.Name=="SchedDate");
			}
			if(apiRowTable.TypeRow==typeof(OpenPmsDentalBusiness.EhrMeasureEvent) && (filter=="DateStart" || filter=="DateEnd")) {
				return apiRowTable.Columns.First(x => x.Name=="DateTEvent");
			}
			string column=filter.EndsWith("From",StringComparison.Ordinal) ? filter.Substring(0,filter.Length-4) : filter.EndsWith("To",StringComparison.Ordinal) ? filter.Substring(0,filter.Length-2) : "";
			return apiRowTable.Columns.FirstOrDefault(x => x.Name==column && (x.Kind==ApiRowKind.Date || x.Kind==ApiRowKind.DateTime));
		}

		///<summary>Of the two filters of a day column.</summary>
		internal static bool IsFrom(string filter) {
			return filter=="DateStart" || filter.EndsWith("From",StringComparison.Ordinal);
		}

		///<summary>PatNum and PatNums are the same column, as are Status and Statuses.</summary>
		private static string GetColumn(ApiRowTable apiRowTable,string filter) {
			return new[] { filter,filter.Substring(0,filter.Length-1),filter.Substring(0,filter.Length-2) }.First(x => apiRowTable.Columns.Any(y => y.Name==x));
		}

		///<summary>A number, or a choice by its name (Status=Received).</summary>
		private static long ToNumber(ApiRowTable apiRowTable,string filter,string value) {
			if(long.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out long number)) {
				return number;
			}
			Type type=TableColumns.GetField(apiRowTable.TypeRow,GetColumn(apiRowTable,filter))!.FieldType;
			return type==typeof(bool) ? (bool.Parse(value) ? 1 : 0) : Convert.ToInt64(Enum.Parse(type,value),CultureInfo.InvariantCulture);
		}

		///<summary>A patient's hidden values by the user's rights alone: the practice's own masks are the program's.</summary>
		private static JsonObject ToJson(MySqlConnection mySqlConnection,ApiRowTable apiRowTable,TableBase row,Func<string,bool> funcHasRight) {
			JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,row);
			foreach(ApiRowColumn apiRowColumn in apiRowTable.Columns) {//texts as they are stored: ToJson cleans them as a save does, with \r\n for every line end
				if(TableColumns.GetField(apiRowTable.TypeRow,apiRowColumn.Name)?.GetValue(row) is string text && jsonObject[apiRowColumn.Name]?.GetValueKind()==System.Text.Json.JsonValueKind.String) {
					jsonObject[apiRowColumn.Name]=text;
				}
			}
			if(row is DbProcedure procedure) {//READS-TP: a member beside the columns
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT COUNT(*) FROM proclingualclassv WHERE ProcNum="+procedure.ProcNum.ToString(CultureInfo.InvariantCulture),mySqlConnection);
				jsonObject[nameof(DbProcedure.IsLingualClassV)]=procedure.Surf.Contains("L") && Convert.ToInt64(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)>0;
			}
			if(apiRowTable!=_tablePatient) {
				return jsonObject;
			}
			if(!funcHasRight(nameof(EnumPermType.PatientDOBView))) {
				jsonObject.Remove(nameof(DbPatient.Birthdate));
			}
			string ssn=(string?)jsonObject[nameof(DbPatient.SSN)]??"";
			if(ssn.Length>4 && !funcHasRight(nameof(EnumPermType.PatientSSNView))) {
				jsonObject[nameof(DbPatient.SSN)]=new string('x',ssn.Length-4)+ssn.Substring(ssn.Length-4);
			}
			return jsonObject;
		}

		private static JsonObject MakeGone() {
			return new JsonObject { ["type"]="https://api.example.com/problems/not_found",["title"]="No such object.",["status"]=404,["code"]="not_found",["instance"]="req-rows-2" };
		}

		private static List<TableBase> GetRows(MySqlConnection mySqlConnection,ApiRowTable apiRowTable,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			using MySqlDataAdapter mySqlDataAdapter=new MySqlDataAdapter(mySqlCommand);
			using DataTable table=new DataTable();
			mySqlDataAdapter.Fill(table);
			Type type=apiRowTable.TypeRow;
			object listRows=type.Assembly.GetType("OpenPmsDentalBusiness.Crud."+type.Name+"Crud",throwOnError:true)!.GetMethod("TableToList",new[] { typeof(DataTable) })!.Invoke(null,new object[] { table })!;
			return ((System.Collections.IEnumerable)listRows).Cast<TableBase>().ToList();
		}
	}
}
