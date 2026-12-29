// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 4 and 5): the Billing List and the Statement window through the OpenPMS API (getBillingList, getStatementEdit): what is asked, and the answers made
// into what the windows draw from the database today. The print batches are the API's already (ApiStatements.ListMailingsWaiting).
// Off in this build: nothing calls it before the windows are moved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbStatement=OpenPmsDentalBusiness.Statement;

namespace OpenPmsDentalBusiness.Api.StatementsArea {
	///<summary>What the Statement window shows of one statement. A part is null where the API has none.</summary>
	public sealed class StatementEditAnswer {
		public DbStatement Statement { get; }
		///<summary>For If-Match with the save, without reading the statement again.</summary>
		public string ETag { get; }
		///<summary>With the fields that the window and the statement's e-mail use: names, salutation, e-mail address, clinic, primary provider, billing type, guarantor. No others are filled.</summary>
		public DbPatient? Patient { get; }
		///<summary>PatNum, SuperFamily and HasSuperBilling are filled, no others; SuperHead the same.</summary>
		public DbPatient? Guarantor { get; }
		public DbPatient? SuperHead { get; }
		///<summary>0: no document, or its record is gone.</summary>
		public long DocNum { get; }

		internal StatementEditAnswer(DbStatement statement,string eTag,DbPatient? patient,DbPatient? guarantor,DbPatient? superHead,long docNum) {
			Statement=statement;
			ETag=eTag;
			Patient=patient;
			Guarantor=guarantor;
			SuperHead=superHead;
			DocNum=docNum;
		}
	}

	///<summary>The answers throw ApiException (invalid_answer) when they cannot be used.</summary>
	public static class BillingReads {
		///<summary>As Statements.GetBilling is asked: orderBy 0 by billing type, 1 by name; listClinicNums empty for all. A dateFrom before 1880 and a dateTo from 2200 on are no limits.</summary>
		public static List<(string name,string? value)> OfBilling(bool isSent,int orderBy,DateTime dateFrom,DateTime dateTo,IReadOnlyList<long> listClinicNums) {
			return new List<(string name,string? value)> {
				("IsSent",isSent ? "true" : null),
				("DateFrom",dateFrom.Year<1880 ? null : ToText(dateFrom)),
				("DateTo",dateTo.Year>=2200 ? null : ToText(dateTo)),
				("ClinicNums",string.Join(",",listClinicNums.Distinct().Select(x => x.ToString(CultureInfo.InvariantCulture)))),
				("Order",orderBy==0 ? "BillingType" : "Name"),
			}.Where(x => !string.IsNullOrEmpty(x.value)).ToList();
		}

		///<summary>The Billing List, as Statements.GetBilling gives it, in the API's order.</summary>
		public static DataTable ReadBilling(JsonObject jsonObject) {
			DataTable table=Statements.MakeBillingTable();
			foreach(BillingListRow item in Read<BillingList>(ApiOperations.GetBillingList,jsonObject,"Items").Items) {
				Statements.AddBillingRow(table,item.StatementNum,item.PatNum,item.ClinicNum??0,item.SuperFamily??0,item.IsSent,ApiStatements.ParseEnum(item.Mode,StatementMode.Mail),
					Patients.GetNameLF(item.LName,item.FName,item.Preferred,item.MiddleI),item.BillingType??0,item.DateLastStatement?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
					(double)item.BalTotal,(double)item.InsEst,(double)item.PayPlanDue);
			}
			return table;
		}

		public static StatementEditAnswer ReadStatementEdit(JsonObject jsonObject) {
			StatementEditWindow statementEditWindow=Read<StatementEditWindow>(ApiOperations.GetStatementEdit,jsonObject,"Statement");
			if(!(jsonObject["Statement"] is JsonObject jsonObjectStatement)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetStatementEdit.OperationId,"Statement");
			}
			//The statement is as getStatement has it, and is read by the same code.
			DbStatement statement=ApiStatements.ToDb(Read<Statement>(ApiOperations.GetStatementEdit,jsonObjectStatement,"Statement"));
			StatementEditWindowPatient? patient=statementEditWindow.Patient;
			return new StatementEditAnswer(statement,statementEditWindow.Statement.ETag,
				patient==null ? null : new DbPatient { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,Salutation=patient.Salutation,
					Email=patient.Email,ClinicNum=patient.ClinicNum??0,PriProv=patient.PriProv??0,BillingType=patient.BillingType??0,Guarantor=patient.Guarantor },
				ToHead(statementEditWindow.Guarantor),ToHead(statementEditWindow.SuperHead),statementEditWindow.Document?.DocNum??0);
		}

		private static DbPatient? ToHead(StatementEditHead? statementEditHead) {
			return statementEditHead==null ? null
				: new DbPatient { PatNum=statementEditHead.PatNum,SuperFamily=statementEditHead.SuperFamily??0,HasSuperBilling=statementEditHead.HasSuperBilling };
		}

		private static T Read<T>(ApiOperation apiOperation,JsonObject jsonObject,string what) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,what);//the reason could quote a value
			}
		}

		private static string ToText(DateTime dateTime) => dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
	}
}
