// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 4 and 5): the Billing List and the Statement window through the OpenPMS API (getBillingList, getStatementEdit): what is asked, and the answers made
// into what the windows draw from the database today. The print batches are the API's already (ApiStatements.ListMailingsWaiting).
// By the switch of the area (ApiRouting.AreasReadInThisBuild).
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
using DbDocument=OpenPmsDentalBusiness.Document;
using DbEmailMessage=OpenPmsDentalBusiness.EmailMessage;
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
		///<summary>As the program stores that a statement has no last date.</summary>
		private static readonly DateTime _dateNoEnd=new DateTime(2200,1,1);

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

		public static ApiListQuestion AskBilling(bool isSent,int orderBy,DateTime dateFrom,DateTime dateTo,IReadOnlyList<long> listClinicNums) {
			return new ApiListQuestion(ApiOperations.GetBillingList,OfBilling(isSent,orderBy,dateFrom,dateTo,listClinicNums));
		}

		///<summary>As Statements.UnsentClinicStatementsExist; clinicNum 0 for all of the user's. It waits for the answer. Throws ApiException.</summary>
		public static bool HasUnsent(long clinicNum) {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>> { KeyValuePair.Create("Limit","0") };
			if(clinicNum!=0) {
				listParameters.Add(KeyValuePair.Create("ClinicNums",clinicNum.ToString(CultureInfo.InvariantCulture)));
			}
			return Read<BillingList>(ApiOperations.GetBillingList,ApiStatements.SendRead<JsonObject>(new ApiCall(ApiOperations.GetBillingList) { Query=listParameters }).Value!,"Count").Count>0;
		}

		///<summary>The statements with what the Billing List's Send and the Statement window for many work with: not whole, never saved by Update. One that is gone is left out. It waits for the answer.
		///Throws ApiException.</summary>
		public static List<DbStatement> GetChosen(List<long> listStatementNums) {
			List<DbStatement> listStatements=new List<DbStatement>();
			foreach(long[] arrayStatementNums in listStatementNums.Distinct().Chunk(ApiTransport.ValuesPerCall)) {
				JsonObject jsonObject=ApiStatements.SendRead<JsonObject>(new ApiCall(ApiOperations.GetBillingList) { Query=new[] {
					KeyValuePair.Create("StatementNums",string.Join(",",arrayStatementNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))),KeyValuePair.Create("Parts","Options"),
					KeyValuePair.Create("Limit",arrayStatementNums.Length.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				foreach(BillingListRow item in Read<BillingList>(ApiOperations.GetBillingList,jsonObject,"Items").Items) {
					BillingListRowOptions? options=item.Options;
					if(options==null) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetBillingList.OperationId,"Options");
					}
					listStatements.Add(new DbStatement { StatementNum=item.StatementNum,PatNum=item.PatNum,SuperFamily=item.SuperFamily??0,IsSent=item.IsSent,Mode_=ApiStatements.ParseEnum(item.Mode,StatementMode.Mail),
						DateSent=item.DateSent?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,StatementType=ApiStatements.ParseEnum(item.StatementType,StmtType.NotSet),
						LimitedCustomFamily=ApiStatements.ParseEnum(item.LimitedCustomFamily,EnumLimitedCustomFamily.None),DateRangeFrom=options.DateRangeFrom?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
						DateRangeTo=options.DateRangeTo?.ToDateTime(TimeOnly.MinValue)??_dateNoEnd,HidePayment=options.HidePayment,Intermingled=options.Intermingled,IsReceipt=options.IsReceipt,
						IsServiceDateView=options.IsServiceDateView,Note=options.Note,NoteBold=options.NoteBold,ShowTransSinceBalZero=options.ShowTransSinceBalZero,SinglePatient=options.SinglePatient });
				}
			}
			return listStatements;
		}

		///<summary>The Billing List, as Statements.GetBilling gives it, in the API's order.</summary>
		public static DataTable ReadBilling(JsonObject jsonObject) {
			DataTable table=Statements.MakeBillingTable();
			foreach(BillingListRow item in Read<BillingList>(ApiOperations.GetBillingList,jsonObject,"Items").Items.DistinctBy(x => x.StatementNum)) {//one that moved between two pages meanwhile
				Statements.AddBillingRow(table,item.StatementNum,item.PatNum,item.ClinicNum??0,item.SuperFamily??0,item.IsSent,ApiStatements.ParseEnum(item.Mode,StatementMode.Mail),
					Patients.GetNameLF(item.LName,item.FName,item.Preferred,item.MiddleI),item.BillingType??0,item.DateLastStatement?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
					(double)item.BalTotal,(double)item.InsEst,(double)item.PayPlanDue);
			}
			return table;
		}

		///<summary>One statement with what the Statement window shows beside it. Null when it is gone. It waits for the answer. Throws ApiException.</summary>
		public static StatementEditAnswer? GetStatementEdit(long statementNum) {
			try {
				return ReadStatementEdit(ApiStatements.SendRead<JsonObject>(new ApiCall(ApiOperations.GetStatementEdit) {
					PathValues=new Dictionary<string,long> { { "StatementNum",statementNum } } }).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>The e-mail of a statement as Statements.GetEmailMessageForStatement makes it, without the attachment. isExcludeTransfers: the document attached was drawn without income transfers.
		///It waits for the answer. Throws ApiException.</summary>
		public static DbEmailMessage GetEmail(long statementNum,bool isExcludeTransfers) {
			StatementEmailPreview statementEmailPreview=ApiStatements.GetEmailPreview(statementNum,isExcludeTransfers,isIncludeAutograph:false);//the e-mail window adds it
			DbEmailMessage emailMessage=new DbEmailMessage { PatNum=statementEmailPreview.PatNum,ToAddress=statementEmailPreview.ToAddress,FromAddress=statementEmailPreview.FromAddress,
				Subject=statementEmailPreview.Subject,BodyText=statementEmailPreview.BodyText,MsgType=EmailMessageSource.Statement };
			BillingEmailHtml.ApplyEmailType(emailMessage,ApiStatements.ParseEnum(statementEmailPreview.HtmlType,EmailType.Regular));
			return emailMessage;
		}

		///<summary>The statement as a CSV file, filed in the patient's images under the name it has always had. Returns the file. It waits for the answers. Throws ApiException, also when the file was made
		///and cannot be filed.</summary>
		public static byte[] FileCsv(DbStatement statement,DbPatient patient,bool isExcludeTransfers) {
			byte[] csv=ApiStatements.GetCsv(statement.StatementNum,isExcludeTransfers);
			long category=Defs.GetImageCat(ImageCategorySpecial.S);
			if(category==0) {
				category=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum;//where the Images module puts a file without a category
			}
			ImagesArea.DocumentSaves.Create(new DbDocument { PatNum=statement.PatNum,DocCategory=category,ImgType=ImageType.Document,FileName=".csv",DateCreated=DateTime.Now,
				Description=patient.LName+patient.FName+statement.DocNum+".csv" },ImagesArea.ImageFile.Of(csv),documentOrigin:DocumentOrigin.StatementCsv);
			return csv;
		}

		///<summary>updateStatements: the changes into each statement. Returns how many are gone or were refused; the others are changed. Throws ApiException.</summary>
		public static int UpdateMany(List<long> listStatementNums,StatementsChange statementsChange,List<string> listNullFields) {
			int countNotUpdated=0;
			foreach(long[] arrayStatementNums in listStatementNums.Distinct().Chunk(1000)) {//the most that one call takes
				JsonObject jsonObject=JsonSerializer.SerializeToNode(new UpdateStatementsRequest { StatementNums=arrayStatementNums.ToList(),Changes=statementsChange },ApiJson.Options)!.AsObject();
				foreach(string name in listNullFields) {
					jsonObject["Changes"]![name]=null;
				}
				countNotUpdated+=ApiStatements.SendRead<StatementsUpdated>(new ApiCall(ApiOperations.UpdateStatements) { Body=jsonObject }).Value!.NotUpdated.Count;
			}
			return countNotUpdated;
		}

		public static StatementEditAnswer ReadStatementEdit(JsonObject jsonObject) {
			StatementEditWindow statementEditWindow=Read<StatementEditWindow>(ApiOperations.GetStatementEdit,jsonObject,"Statement");
			if(!(jsonObject["Statement"] is JsonObject jsonObjectStatement)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetStatementEdit.OperationId,"Statement");
			}
			//The statement is as getStatement has it, and is read by the same code.
			DbStatement statement=ApiStatements.ToDb(Read<Statement>(ApiOperations.GetStatementEdit,jsonObjectStatement,"Statement"));
			if(statement.DateRangeTo.Year<1880) {
				statement.DateRangeTo=_dateNoEnd;
			}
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
