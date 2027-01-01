// SP-STMT (docs/specs/scheduled-processes-api.md, section 4; the owner, 2026-12-12: the statements area moves to the API whole, mail statements in a
// print batch, the practice's layouts): the statements area and aging through the OpenPMS API, which is the one writer of statement,
// statementprod, stmtlink, dunning, ebill, a statement's document and the stored aging (specification OpenPMS-Dental-API 40a9198; the service's
// design docs/statements-area.md, section 13, the call-site table). One method per write of the program, and the mapping between the API's objects
// and the program's table classes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbDunning=OpenPmsDentalBusiness.Dunning;
using DbEbill=OpenPmsDentalBusiness.Ebill;
using DbStatement=OpenPmsDentalBusiness.Statement;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The statements area through the signed-in user's session (ApiConnection). The business methods (Statements, StatementProds, Dunnings,
	///Ebills, Ledgers' aging) and the billing windows call these once ApiRouting.IsRouted(ApiArea.Statements) is true. The API writes the security
	///log entries with the program's texts, so these methods write none. Throws ApiException.</summary>
	public static class ApiStatements {
		public const string ResourcePath="/statements";
		public const string JobsPath="/workflow/jobs";
		///<summary>The API does every statement and aging write the program does (specification 40a9198).</summary>
		public const string FeatureStatementsArea="StatementsArea";
		///<summary>The Statements and Aging job types are available (the practice's billing runs).</summary>
		public const string FeatureStatements="Statements";
		public const string FeatureAging="Aging";
		///<summary>On JobsPath: createBillingStatements takes DunningAllClinics among its ClinicNums. Not needed for the area to be served.</summary>
		public const string FeatureDunningAllClinics="DunningAllClinics";
		///<summary>Among the ClinicNums of createBillingStatements: the dunning messages of "All" clinics are taken too (their own ClinicNum).</summary>
		public const long DunningAllClinics=-2;
		public const string MediaPdf="application/pdf";
		public const string MediaCsv="text/csv";
		public const string MediaXml="application/xml";
		///<summary>The most statements, guarantors or items one call takes (the specification's maxItems).</summary>
		public const int MaxStatementsPerDelete=1000;
		public const int MaxFamiliesPerAging=1000;
		public const int MaxStatementsPerSend=10000;
		public const int MaxLateChargeItems=5000;
		///<summary>The values of deleteStatements' Documents.</summary>
		public const string DocumentsWhenPermitted="WhenPermitted";
		public const string DocumentsCancelled="Cancelled";
		public const string DocumentsNever="Never";
		///<summary>The values of deleteStatements' From (the security log's wording).</summary>
		public const string FromBillingList="BillingList";
		public const string FromStatementWindow="StatementWindow";
		public const string FromAccountModule="AccountModule";

		///<summary>The operations the area's adapters use; the server must list them all, and the features (ApiRouting.GetFeature, JobFeatures), for the area to be served.
		///</summary>
		public static string[] OperationIds { get; }=new[] {
			"createStatement","getStatement","updateStatement","deleteStatements","detachStatementDocument","createStatementInvoice",
			"createLimitedStatement","deleteStatementDocument","createStatementDocument","setStatementProdsLateCharge","clearStatementProdsLateCharge",
			"listEbills","createEbill","getEbill","updateEbill","deleteEbill","setEbillCredentials","getDunning","createDunning","updateDunning",
			"deleteDunning","updateAccountAging","updateFamiliesAging","runAging","getAgingRunProgress","createBillingStatements","sendStatements",
			"getStatementRun","getStatementRunFile","getStatementPdf","listStatementMailings","getStatementMailing","getStatementMailingDocument",
			"markStatementMailingPrinted","markStatementMailingMailed","cancelStatementMailing","cancelWorkflowRun",
		};

		///<summary>The job types the area's runs need, as (resource path, feature), besides StatementsArea on /statements (ApiRouting.GetFeature):
		///the API lists the three together (the service's design, section 1).</summary>
		public static IReadOnlyList<(string path,string feature)> JobFeatures { get; }=new[] { (JobsPath,FeatureStatements),(JobsPath,FeatureAging) };

		///<summary>Whether createBillingStatements takes DunningAllClinics. False while the capabilities have not been read.</summary>
		public static bool IsDunningAllClinicsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,JobsPath,FeatureDunningAllClinics);
		}

		#region Session
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		///<summary>Tests only: what the session's API serves. Null in the program, which uses ApiConnection's.</summary>
		public static Func<SystemCapabilities?>? FuncGetCapabilitiesOverride { get; set; }

		private static ApiSession GetSession() {
			return FuncGetSessionOverride!=null ? FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		///<summary>For the reads of the Billing List (BillingReads).</summary>
		internal static ApiResponse<T> SendRead<T>(ApiCall apiCall) where T:class {
			return Send<T>(apiCall);
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		///<summary>Something new. saved, actionChanged: KeptCreates.Send.</summary>
		private static ApiResponse<T> SendNew<T>(object saved,ApiCall apiCall,Action<T>? actionChanged=null,bool isOfClick=false,Func<T,bool>? funcIsThere=null) where T:class {
			return Rows.KeptCreates.Send<T>(GetSession(),saved,apiCall,actionChanged,isOfClick:isOfClick,funcIsThere:funcIsThere);
		}

		///<summary>The statement as it is stored now; a 404 when it was deleted.</summary>
		private static Statement ReadStored(Statement statement) {
			return Send<Statement>(new ApiCall(ApiOperations.GetStatement) { PathValues=PathStatement(statement.StatementNum??0) }).Value!;
		}

		private static Dictionary<string,long> PathStatement(long statementNum) {
			return new Dictionary<string,long> { { "StatementNum",statementNum } };
		}

		private static Dictionary<string,long> PathRun(long runNum) {
			return new Dictionary<string,long> { { "RunNum",runNum } };
		}

		private static Dictionary<string,long> PathMailing(long mailingNum) {
			return new Dictionary<string,long> { { "MailingNum",mailingNum } };
		}

		private static KeyValuePair<string,string> QueryBool(string name,bool value) {
			return new KeyValuePair<string,string>(name,value ? "true" : "false");
		}

		///<summary>A media answer, refused as a whole unless it has the media type asked for (a PDF must also start with %PDF-).</summary>
		private static byte[] ReadMedia(ApiCall apiCall,string mediaType) {
			ApiMedia apiMedia=GetSession().SendForMedia(apiCall,new[] { mediaType });
			if(mediaType==MediaPdf && !IsPdf(apiMedia.Bytes)) {
				throw new ApiException(apiCall.Operation.OperationId,apiMedia.Status,"invalid_answer","","The OpenPMS API's answer to "
					+apiCall.Operation.OperationId+" is not a PDF.");
			}
			return apiMedia.Bytes;
		}

		///<summary>True when bytes start with a PDF header (%PDF-).</summary>
		public static bool IsPdf(byte[] bytes) {
			return bytes.Length>=5 && bytes[0]==(byte)'%' && bytes[1]==(byte)'P' && bytes[2]==(byte)'D' && bytes[3]==(byte)'F' && bytes[4]==(byte)'-';
		}
		#endregion Session

		#region Statements
		///<summary>createStatement: the statement as the program built it; the API sets what it computes (the balances, the invoice's adjustment total).
		///Sets and returns its StatementNum. isSinceBalZero: the API works out the first day (since when the account owes something), and it comes back into statement.</summary>
		public static long Create(DbStatement statement,bool isSinceBalZero=false) {
			StatementNew statementNew=new StatementNew {
				PatNum=statement.PatNum,
				SuperFamily=statement.SuperFamily,
				DateSent=ToDate(statement.DateSent),
				DateRangeFrom=ToDate(statement.DateRangeFrom),
				DateRangeTo=ToDate(statement.DateRangeTo),
				Note=statement.Note??"",
				NoteBold=statement.NoteBold??"",
				Mode=statement.Mode_.ToString(),
				HidePayment=statement.HidePayment,
				SinglePatient=statement.SinglePatient,
				Intermingled=statement.Intermingled,
				IsSent=statement.IsSent,
				IsReceipt=statement.IsReceipt,
				IsInvoice=statement.IsInvoice,
				IsInvoiceCopy=statement.IsInvoiceCopy,
				EmailSubject=statement.EmailSubject??"",
				EmailBody=statement.EmailBody??"",
				StatementType=statement.StatementType.ToString(),
				SmsSendStatus=statement.SmsSendStatus.ToString(),
				LimitedCustomFamily=statement.LimitedCustomFamily.ToString(),
				ShowTransSinceBalZero=statement.ShowTransSinceBalZero,
				IsServiceDateView=statement.IsServiceDateView,
			};
			if(isSinceBalZero) {
				statementNew.IsSinceBalZero=true;
				statementNew.DateRangeFrom=null;
			}
			Statement statementApi=SendNew<Statement>(statement,new ApiCall(ApiOperations.CreateStatement) { Body=statementNew },isOfClick:true,funcIsThere:x => ReadStored(x)!=null).Value!;
			CopyComputed(statementApi,statement,isSinceBalZero);
			statement.StatementNum=statementApi.StatementNum??0;
			return statement.StatementNum;
		}

		///<summary>getStatement.</summary>
		public static DbStatement Get(long statementNum) {
			return ToDb(Send<Statement>(new ApiCall(ApiOperations.GetStatement) { PathValues=PathStatement(statementNum) }).Value!);
		}

		///<summary>Null when there is none, or none any more.</summary>
		public static DbStatement? GetOrNull(long statementNum) {
			if(statementNum<=0) {
				return null;
			}
			try {
				return Get(statementNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>updateStatement with every field the program edits (never DocNum: a document is filed or removed by its own operations). Read first
		///for its ETag. The values the API computes come back into statement; with isSinceBalZero the first day too.</summary>
		public static void Update(DbStatement statement,bool isSinceBalZero=false) {
			ApiResponse<Statement> apiResponseRead=Send<Statement>(new ApiCall(ApiOperations.GetStatement) { PathValues=PathStatement(statement.StatementNum) });
			StatementChange statementChange=ToUpdate(statement,out List<string> listNullFields);
			if(isSinceBalZero) {
				statementChange.IsSinceBalZero=true;
				statementChange.DateRangeFrom=null;
				listNullFields.Remove(nameof(StatementChange.DateRangeFrom));//left out: the API takes one or the other
			}
			try {
				Statement statementApi=Send<Statement>(new ApiCall(ApiOperations.UpdateStatement) { PathValues=PathStatement(statement.StatementNum),
					Body=statementChange,NullFields=listNullFields,IfMatch=apiResponseRead.ETag }).Value!;
				CopyComputed(statementApi,statement,isSinceBalZero);
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,"statement");
			}
		}

		///<summary>updateStatement with what was changed since statementOld, the window's last reading; whatever else was changed in it since stays: one that was sent meanwhile stays sent (ChangedFields.Save).
		///isSinceBalZero: the API works out the first day, which goes for a change by itself. The values the API computes come back into statement. False when nothing was changed.</summary>
		public static bool Update(DbStatement statement,DbStatement statementOld,bool isSinceBalZero=false) {
			Dictionary<string,long> dictPath=PathStatement(statementOld.StatementNum);
			JsonObject ToCompared(DbStatement statementCompared) {
				JsonObject jsonObject=ToBody(statementCompared);
				if(statementCompared.DateRangeTo.Year>=2100) {//no last day, as none is
					jsonObject["DateRangeTo"]=null;
				}
				if(isSinceBalZero) {
					jsonObject.Remove("DateRangeFrom");
				}
				return jsonObject;
			}
			Statement? statementSaved=null;
			DbStatement? statementStored=Rows.ChangedFields.Save(statement,statementOld,"statement",ApiOperations.UpdateStatement,ToBody,() => {
				ApiResponse<Statement> apiResponse=Send<Statement>(new ApiCall(ApiOperations.GetStatement) { PathValues=dictPath });
				return (ToDb(apiResponse.Value!),apiResponse.ETag);
			},(body,eTag) => {
				statementSaved=Send<Statement>(new ApiCall(ApiOperations.UpdateStatement) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!;
				return ToDb(statementSaved);
			},ToCompared,isSinceBalZero ? new JsonObject { ["IsSinceBalZero"]=true } : null);
			if(statementSaved!=null) {
				CopyComputed(statementSaved,statement,isSinceBalZero);
				if(isSinceBalZero) {
					statementOld.DateRangeFrom=statement.DateRangeFrom;
				}
			}
			return statementStored!=null;
		}

		private static JsonObject ToBody(DbStatement statement) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(ToUpdate(statement,out List<string> listNullFields),ApiJson.Options)!.AsObject();
			listNullFields.ForEach(x => jsonObject[x]=null);
			return jsonObject;
		}

		///<summary>The update body of a statement: the fields the program's windows edit, with the names of those sent as null (no date).</summary>
		public static StatementChange ToUpdate(DbStatement statement,out List<string> listNullFields) {
			listNullFields=new List<string>();
			StatementChange statementChange=new StatementChange {
				PatNum=statement.PatNum,
				SuperFamily=statement.SuperFamily,
				DateSent=ToDate(statement.DateSent),
				DateRangeFrom=ToDate(statement.DateRangeFrom),
				DateRangeTo=ToDate(statement.DateRangeTo),
				Note=statement.Note??"",
				NoteBold=statement.NoteBold??"",
				Mode=statement.Mode_.ToString(),
				HidePayment=statement.HidePayment,
				SinglePatient=statement.SinglePatient,
				Intermingled=statement.Intermingled,
				IsSent=statement.IsSent,
				IsReceipt=statement.IsReceipt,
				IsInvoice=statement.IsInvoice,
				IsInvoiceCopy=statement.IsInvoiceCopy,
				EmailSubject=statement.EmailSubject??"",
				EmailBody=statement.EmailBody??"",
				StatementType=statement.StatementType.ToString(),
				SmsSendStatus=statement.SmsSendStatus.ToString(),
				LimitedCustomFamily=statement.LimitedCustomFamily.ToString(),
				ShowTransSinceBalZero=statement.ShowTransSinceBalZero,
				IsServiceDateView=statement.IsServiceDateView,
			};
			if(statementChange.DateSent==null) {
				listNullFields.Add("DateSent");
			}
			if(statementChange.DateRangeFrom==null) {
				listNullFields.Add("DateRangeFrom");
			}
			if(statementChange.DateRangeTo==null) {
				listNullFields.Add("DateRangeTo");
			}
			return statementChange;
		}

		///<summary>deleteStatements, at most MaxStatementsPerDelete a call. documents: DocumentsWhenPermitted, DocumentsCancelled (a statement the
		///user just made and left) or DocumentsNever; from: where the user deleted them (FromBillingList writes the Billing List's log line once).
		///Returns what was deleted and what was not, with why. isUnsentOnly: one that was sent meanwhile is left, by an API that knows how (IsUnsentOnlyServed); any other deletes it, as without.</summary>
		public static StatementDeleteResult Delete(IReadOnlyList<long> listStatementNums,string documents,string from,bool isUnsentOnly=false) {
			StatementDeleteResult statementDeleteResult=new StatementDeleteResult();
			if(isUnsentOnly && listStatementNums.Count>0) {
				GetSession();//what the API serves is read when the session opens
				isUnsentOnly=IsUnsentOnlyServed(FuncGetCapabilitiesOverride!=null ? FuncGetCapabilitiesOverride() : ApiConnection.GetCapabilities());
			}
			for(int i=0;i<listStatementNums.Count;i+=MaxStatementsPerDelete) {
				StatementDeleteResult statementDeleteResultPart=Send<StatementDeleteResult>(new ApiCall(ApiOperations.DeleteStatements) {
					Body=new DeleteStatementsRequest { StatementNums=listStatementNums.Skip(i).Take(MaxStatementsPerDelete).ToList(),Documents=documents,From=from,UnsentOnly=isUnsentOnly ? true : (bool?)null }
				}).Value!;
				statementDeleteResult.Deleted.AddRange(statementDeleteResultPart.Deleted);
				statementDeleteResult.NotDeleted.AddRange(statementDeleteResultPart.NotDeleted);
				if(statementDeleteResultPart.DocumentsKept!=null) {
					statementDeleteResult.DocumentsKept??=new List<long>();
					statementDeleteResult.DocumentsKept.AddRange(statementDeleteResultPart.DocumentsKept);
				}
			}
			return statementDeleteResult;
		}

		///<summary>UnsentOnly came with getBillingList. An API before it passes over the member and deletes the sent statements too, so it is never told that they would be left.</summary>
		public static bool IsUnsentOnlyServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.GetBillingList.OperationId });
		}

		///<summary>Whether the API names one of its three faults. Any other reason, with UnsentOnly, is that the statement was sent meanwhile.</summary>
		public static bool IsNotDeletedByFault(StatementDeleteResultNotDeletedItem statementNotDeleted) {
			return statementNotDeleted.Reason=="on_a_sheet" || statementNotDeleted.Reason=="file_in_use" || statementNotDeleted.Reason=="images_unavailable";
		}

		///<summary>The reasons statements were not deleted, one line each ("statement #12: reason", the reference form a message box names, NAMES-2
		///record-names-2.md, section 5.4), or "" when all were.</summary>
		public static string GetNotDeletedText(StatementDeleteResult statementDeleteResult) {
			return string.Join("\r\n",statementDeleteResult.NotDeleted.Select(x => RecordReferenceText.Of(RecordKind.Statement,x.StatementNum)+": "
				+GetNotDeletedReason(x)));
		}

		///<summary>The API's three reasons in words. One that it gets later is a general sentence; what the API said is in the log.</summary>
		private static string GetNotDeletedReason(StatementDeleteResultNotDeletedItem statementNotDeleted) {
			switch(statementNotDeleted.Reason) {
				case "on_a_sheet":
					return Lans.g("Statements","Its stored copy is referenced by sheets.");
				case "file_in_use":
					return Lans.g("Statements","The file of its stored copy is open somewhere. Close it and try again.");
				case "images_unavailable":
					return Lans.g("Statements","The images folder cannot be reached. Try again later.");
				default:
					ApiLog.Write("The API did not delete statement "+statementNotDeleted.StatementNum.ToString(CultureInfo.InvariantCulture)+": "+statementNotDeleted.Reason);
					return Lans.g("Statements","It could not be deleted.");
			}
		}

		///<summary>detachStatementDocument, after a statement's document was deleted in Imaging: the statements that had it no longer do.</summary>
		public static void DetachDocument(long docNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DetachStatementDocument) { Body=new DetachStatementDocumentRequest { DocNum=docNum } });
		}

		///<summary>createStatementInvoice: the invoice of the chosen items (procedures, adjustments, payment plan charges), made in one step.</summary>
		public static DbStatement CreateInvoice(long patNum,long superFamily,List<long> listProcNums,List<long> listAdjNums,List<long> listPayPlanChargeNums,
			bool isServiceDateView)
		{
			CreateStatementInvoiceRequest createStatementInvoiceRequest=new CreateStatementInvoiceRequest {
				PatNum=patNum,
				SuperFamily=superFamily==0 ? (long?)null : superFamily,
				ProcNums=listProcNums,
				AdjNums=listAdjNums,
				PayPlanChargeNums=listPayPlanChargeNums,
				IsServiceDateView=isServiceDateView,
			};
			return ToDb(SendNew<Statement>(new object(),new ApiCall(ApiOperations.CreateStatementInvoice) { Body=createStatementInvoiceRequest },funcIsThere:x => ReadStored(x)!=null).Value!);
		}

		///<summary>createLimitedStatement: a limited statement of the chosen patients and items, with its links.</summary>
		public static DbStatement CreateLimited(long patNum,List<long> listPatNums,List<long> listProcNums,List<long> listAdjNums,List<long> listPayNums,
			List<long> listClaimNums,long superFamily,EnumLimitedCustomFamily limitedCustomFamily)
		{
			CreateLimitedStatementRequest createLimitedStatementRequest=new CreateLimitedStatementRequest {
				PatNum=patNum,
				PatNums=listPatNums,
				ProcNums=listProcNums,
				AdjNums=listAdjNums,
				PayNums=listPayNums,
				ClaimNums=listClaimNums,
				SuperFamily=superFamily==0 ? (long?)null : superFamily,
				LimitedCustomFamily=limitedCustomFamily.ToString(),
			};
			return ToDb(SendNew<Statement>(new object(),new ApiCall(ApiOperations.CreateLimitedStatement) { Body=createLimitedStatementRequest },funcIsThere:x => ReadStored(x)!=null).Value!);
		}

		///<summary>createStatementDocument: the statement drawn from the practice's layout, filed in the patient's documents (Statement category),
		///attached to it with its statement products. Returns the statement with its DocNum and DateSent.</summary>
		public static DbStatement CreateDocument(long statementNum,bool isIncludePatientLastName,bool isExcludeTransfers) {
			return ToDb(SendNew<Statement>(new object(),new ApiCall(ApiOperations.CreateStatementDocument) { PathValues=PathStatement(statementNum),
				Body=new CreateStatementDocumentRequest { IncludePatientLastName=isIncludePatientLastName,ExcludeTransfers=isExcludeTransfers } },funcIsThere:x => ReadStored(x).DocNum==x.DocNum).Value!);
		}

		///<summary>What createStatementDocument answered into the statement that a window holds: its document and date, and the balances, which the API brought up to date before it drew the
		///statement (the exported CSV shows them).</summary>
		public static void CopyFiled(DbStatement statementFiled,DbStatement statement) {
			statement.DocNum=statementFiled.DocNum;
			statement.DateSent=statementFiled.DateSent;
			statement.IsBalValid=statementFiled.IsBalValid;
			statement.InsEst=statementFiled.InsEst;
			statement.BalTotal=statementFiled.BalTotal;
		}

		///<summary>deleteStatementDocument: the statement's archived copy deleted (the Sent box unchecked to edit it). Returns the statement. A copy that a sheet shows is
		///refused, with the program's words and the dates of the sheets. funcGetSheetDates: as in DocumentSaves.Delete.</summary>
		public static DbStatement DeleteDocument(long statementNum,long docNum,Func<DbDocument,List<DateTime>>? funcGetSheetDates=null) {
			try {
				return ToDb(Send<Statement>(new ApiCall(ApiOperations.DeleteStatementDocument) { PathValues=PathStatement(statementNum) }).Value!);
			}
			catch(ApiException ex) when(ImagesArea.ImagesCalls.IsOnASheet(ex)) {
				DbDocument document=funcGetSheetDates==null && !ImagesArea.SheetRows.IsOn() ? Documents.GetByNum(docNum) : new DbDocument { DocNum=docNum };//a statement's document has no pair
				throw ImagesArea.DocumentSaves.MakeOnASheet(ex,new[] { document },funcGetSheetDates)??ex;
			}
		}

		///<summary>getStatementPdf: the statement's document, or with isFresh the statement drawn now from the practice's layout (nothing is filed).
		///</summary>
		public static byte[] GetPdf(long statementNum,bool isFresh,bool isIncludePatientLastName,bool isExcludeTransfers) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetStatementPdf) {
				PathValues=PathStatement(statementNum),
				Query=new[] { QueryBool("Fresh",isFresh),QueryBool("IncludePatientLastName",isIncludePatientLastName),
					QueryBool("ExcludeTransfers",isExcludeTransfers) },
				Timeout=TimeSpan.FromSeconds(120),
			};
			return ReadMedia(apiCall,MediaPdf);
		}

		///<summary>getStatementCsv: the statement as a CSV file, as Statements.MakeCsv makes it. isExcludeTransfers: as its document was drawn, so that both have the same rows. Nothing is filed.</summary>
		public static byte[] GetCsv(long statementNum,bool isExcludeTransfers) {
			return ReadMedia(new ApiCall(ApiOperations.GetStatementCsv) { PathValues=PathStatement(statementNum),Query=new[] { QueryBool("ExcludeTransfers",isExcludeTransfers) },
				Timeout=TimeSpan.FromSeconds(120) },MediaCsv);
		}

		///<summary>previewStatementEmail: the e-mail of a statement. isIncludeAutograph: false for a window that adds the sender's autograph itself. Nothing is saved or sent.</summary>
		public static StatementEmailPreview GetEmailPreview(long statementNum,bool isExcludeTransfers,bool isIncludeAutograph) {
			return Send<StatementEmailPreview>(new ApiCall(ApiOperations.PreviewStatementEmail) { PathValues=PathStatement(statementNum),
				Query=new[] { QueryBool("ExcludeTransfers",isExcludeTransfers),QueryBool("IncludeAutograph",isIncludeAutograph) } }).Value!;
		}
		#endregion Statements

		#region Statement products
		///<summary>setStatementProdsLateCharge: the late charge adjustment adjNum is recorded on the statement products of these items on statements up
		///to dateMax.</summary>
		public static void SetLateCharge(long adjNum,DateTime dateMax,List<long> listProcNums,List<long> listAdjNums,List<long> listPayPlanChargeNums) {
			Send<StatementProdList>(new ApiCall(ApiOperations.SetStatementProdsLateCharge) { Body=new SetStatementProdsLateChargeRequest {
				AdjNum=adjNum,DateMax=DateOnly.FromDateTime(dateMax),ProcNums=listProcNums,AdjNums=listAdjNums,PayPlanChargeNums=listPayPlanChargeNums } });
		}

		///<summary>clearStatementProdsLateCharge: the late charge adjustments were deleted; no statement product names them any more.</summary>
		public static void ClearLateCharge(IReadOnlyList<long> listAdjNums) {
			for(int i=0;i<listAdjNums.Count;i+=MaxLateChargeItems) {
				Send<StatementProdList>(new ApiCall(ApiOperations.ClearStatementProdsLateCharge) {
					Body=new ClearStatementProdsLateChargeRequest { AdjNums=listAdjNums.Skip(i).Take(MaxLateChargeItems).ToList() } });
			}
		}
		#endregion Statement products

		#region E-bills
		///<summary>listEbills: the electronic billing rows, each saying whether its sign-in is kept (HasCredentials); the sign-in itself never comes back.
		///</summary>
		public static List<Ebill> ListEbills() {
			return Send<EbillList>(new ApiCall(ApiOperations.ListEbills)).Value!.Items.Where(x => x!=null).ToList();
		}

		public static long CreateEbill(DbEbill ebill) {
			return CreateEbill(ebill,out _);
		}

		///<summary>ebillStored: what is there now. Other than ebill when that was changed in its window after a try that got no answer: the caller then saves the change.</summary>
		public static long CreateEbill(DbEbill ebill,out DbEbill ebillStored) {
			DbEbill? ebillFirst=null;
			Ebill ebillApi=SendNew<Ebill>(ebill,new ApiCall(ApiOperations.CreateEbill) { Body=new EbillCreate { ClinicNum=ebill.ClinicNum,
				ClientAcctNumber=ebill.ClientAcctNumber??"",PracticeAddress=ebill.PracticeAddress.ToString(),RemitAddress=ebill.RemitAddress.ToString() } },x => ebillFirst=ToDbEbill(x),
				funcIsThere:x => Send<Ebill>(new ApiCall(ApiOperations.GetEbill) { PathValues=new Dictionary<string,long> { { "EbillNum",x.EbillNum??0 } } }).Value!=null).Value!;
			ebill.EbillNum=ebillApi.EbillNum??0;
			ebillStored=ebillFirst??ebill.Copy();
			return ebill.EbillNum;
		}

		///<summary>updateEbill with what was changed since ebillOld, the window's last reading (ChangedFields.Save). False when nothing was. Throws ApiFieldsChangedException, which for a clinic's names
		///the clinic first: the window saves the accounts of several.</summary>
		public static bool UpdateEbill(DbEbill ebill,DbEbill ebillOld) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "EbillNum",ebill.EbillNum } };
			try {
				return Rows.ChangedFields.Save(ebill,ebillOld,"account",ApiOperations.UpdateEbill,x => new JsonObject { [nameof(EbillUpdate.ClinicNum)]=x.ClinicNum,
					[nameof(EbillUpdate.ClientAcctNumber)]=x.ClientAcctNumber??"",[nameof(EbillUpdate.PracticeAddress)]=x.PracticeAddress.ToString(),
					[nameof(EbillUpdate.RemitAddress)]=x.RemitAddress.ToString() },() => {
						ApiResponse<Ebill> apiResponse=Send<Ebill>(new ApiCall(ApiOperations.GetEbill) { PathValues=dictPath });
						return (ToDbEbill(apiResponse.Value!),apiResponse.ETag);
					},(body,eTag) => ToDbEbill(Send<Ebill>(new ApiCall(ApiOperations.UpdateEbill) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!))!=null;
			}
			catch(Rows.ApiFieldsChangedException ex) when(ebill.ClinicNum!=0 && ex.Stored.All(x => x.Key!=nameof(EbillUpdate.ClinicNum))) {
				throw new Rows.ApiFieldsChangedException(ApiOperations.UpdateEbill,"account",
					ex.Stored.Prepend(KeyValuePair.Create(nameof(EbillUpdate.ClinicNum),(JsonNode?)ebill.ClinicNum)).ToList(),ex.Accept);
			}
		}

		///<summary>deleteEbill, read first for its ETag.</summary>
		public static void DeleteEbill(long ebillNum) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "EbillNum",ebillNum } };
			try {
				ApiResponse<Ebill> apiResponseRead=Send<Ebill>(new ApiCall(ApiOperations.GetEbill) { PathValues=dictPath });
				Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEbill) { PathValues=dictPath,IfMatch=apiResponseRead.ETag });
			}
			catch(ApiException ex) when(ex.Status==404) {
				//Deleted meanwhile, by somebody else or by a try whose answer was lost.
			}
		}

		private static DbEbill ToDbEbill(Ebill ebillApi) {
			return new DbEbill { EbillNum=ebillApi.EbillNum??0,ClinicNum=ebillApi.ClinicNum??0,ClientAcctNumber=ebillApi.ClientAcctNumber??"",
				PracticeAddress=Email.ApiEmail.ParseEnum(ebillApi.PracticeAddress,EbillAddress.PracticePhysical),
				RemitAddress=Email.ApiEmail.ParseEnum(ebillApi.RemitAddress,EbillAddress.PracticePhysical) };
		}

		///<summary>setEbillCredentials: the sign-in of the electronic statement service, kept in the API's key store; blank user name and password clear
		///it. Never read back.</summary>
		public static void SetEbillCredentials(long ebillNum,string userName,string password) {
			bool isClear=string.IsNullOrEmpty(userName) && string.IsNullOrEmpty(password);//Both null, by their names, removes them (the clinic then uses the default's).
			Send<Ebill>(new ApiCall(ApiOperations.SetEbillCredentials) { PathValues=new Dictionary<string,long> { { "EbillNum",ebillNum } },
				Body=new SetEbillCredentialsRequest { UserName=isClear ? null : userName,Password=isClear ? null : password },
				NullFields=isClear ? new[] { nameof(SetEbillCredentialsRequest.UserName),nameof(SetEbillCredentialsRequest.Password) } : null });
		}
		#endregion E-bills

		#region Dunning messages
		public static long CreateDunning(DbDunning dunning) {
			Dunning dunningApi=SendNew<Dunning>(dunning,new ApiCall(ApiOperations.CreateDunning) { Body=new DunningCreate { DunMessage=dunning.DunMessage??"",
				BillingType=dunning.BillingType,AgeAccount=dunning.AgeAccount,InsIsPending=dunning.InsIsPending.ToString(),MessageBold=dunning.MessageBold??"",
				EmailSubject=dunning.EmailSubject??"",EmailBody=dunning.EmailBody??"",DaysInAdvance=dunning.DaysInAdvance,ClinicNum=dunning.ClinicNum,
				IsSuperFamily=dunning.IsSuperFamily,EmailType=dunning.EmailType.ToString() } }).Value!;
			dunning.DunningNum=dunningApi.DunningNum??0;
			return dunning.DunningNum;
		}

		///<summary>updateDunning: what was changed since dunningOld, the window's last reading (ChangedFields.Save). False when nothing was.</summary>
		public static bool UpdateDunning(DbDunning dunning,DbDunning dunningOld) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "DunningNum",dunning.DunningNum } };
			return Rows.ChangedFields.Save(dunning,dunningOld,"dunning message",ApiOperations.UpdateDunning,x => new JsonObject { [nameof(DunningUpdate.DunMessage)]=x.DunMessage??"",
				[nameof(DunningUpdate.BillingType)]=x.BillingType,[nameof(DunningUpdate.AgeAccount)]=(int)x.AgeAccount,[nameof(DunningUpdate.InsIsPending)]=x.InsIsPending.ToString(),
				[nameof(DunningUpdate.MessageBold)]=x.MessageBold??"",[nameof(DunningUpdate.EmailSubject)]=x.EmailSubject??"",[nameof(DunningUpdate.EmailBody)]=x.EmailBody??"",
				[nameof(DunningUpdate.DaysInAdvance)]=x.DaysInAdvance,[nameof(DunningUpdate.ClinicNum)]=x.ClinicNum,[nameof(DunningUpdate.IsSuperFamily)]=x.IsSuperFamily,
				[nameof(DunningUpdate.EmailType)]=x.EmailType.ToString() },() => {
					ApiResponse<Dunning> apiResponse=Send<Dunning>(new ApiCall(ApiOperations.GetDunning) { PathValues=dictPath });
					return (ToDbDunning(apiResponse.Value!),apiResponse.ETag);
				},(body,eTag) => ToDbDunning(Send<Dunning>(new ApiCall(ApiOperations.UpdateDunning) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!))!=null;
		}

		private static DbDunning ToDbDunning(Dunning dunning) {
			return new DbDunning { DunningNum=dunning.DunningNum??0,DunMessage=dunning.DunMessage??"",BillingType=dunning.BillingType??0,AgeAccount=(byte)(dunning.AgeAccount??0),
				InsIsPending=Email.ApiEmail.ParseEnum(dunning.InsIsPending,YN.Unknown),MessageBold=dunning.MessageBold??"",EmailSubject=dunning.EmailSubject??"",EmailBody=dunning.EmailBody??"",
				DaysInAdvance=dunning.DaysInAdvance??0,ClinicNum=dunning.ClinicNum??0,IsSuperFamily=dunning.IsSuperFamily??false,
				EmailType=Email.ApiEmail.ParseEnum(dunning.EmailType,OpenPmsDentalBusiness.EmailType.Regular) };
		}

		///<summary>deleteDunning, read first for its ETag.</summary>
		public static void DeleteDunning(long dunningNum) {
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "DunningNum",dunningNum } };
			ApiResponse<Dunning> apiResponseRead=Send<Dunning>(new ApiCall(ApiOperations.GetDunning) { PathValues=dictPath });
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteDunning) { PathValues=dictPath,IfMatch=apiResponseRead.ETag });
		}
		#endregion Dunning messages

		#region Aging
		///<summary>updateAccountAging: the family of patNum aged now, as of the practice's today; the stored figures.</summary>
		public static AccountModuleAging UpdateAccountAging(long patNum) {
			return Send<AccountModuleAging>(new ApiCall(ApiOperations.UpdateAccountAging) {
				PathValues=new Dictionary<string,long> { { "PatNum",patNum } } }).Value!;
		}

		///<summary>updateFamiliesAging: the families of these patients aged now, MaxFamiliesPerAging a call. Returns the patients whose family failed.
		///</summary>
		public static List<long> UpdateFamiliesAging(IReadOnlyList<long> listPatNums) {
			List<long> listFailed=new List<long>();
			List<long> listDistinct=listPatNums.Where(x => x>0).Distinct().ToList();
			for(int i=0;i<listDistinct.Count;i+=MaxFamiliesPerAging) {
				AccountModuleAgingUpdate accountModuleAgingUpdate=Send<AccountModuleAgingUpdate>(new ApiCall(ApiOperations.UpdateFamiliesAging) {
					Body=new UpdateFamiliesAgingRequest { PatNums=listDistinct.Skip(i).Take(MaxFamiliesPerAging).ToList() } }).Value!;
				listFailed.AddRange(accountModuleAgingUpdate.Failed);
			}
			return listFailed;
		}

		///<summary>runAging: aging of all families. Without isForce, the run of today is answered when aging already ran today; a run going is answered
		///as it is.</summary>
		public static AccountModuleAgingRun RunAging(bool isForce) {
			return Send<AccountModuleAgingRun>(new ApiCall(ApiOperations.RunAging) { Body=new RunAgingRequest { Force=isForce } }).Value!;
		}

		///<summary>getAgingRunProgress: the latest aging of all families.</summary>
		public static AccountModuleAgingRun GetAgingRunProgress() {
			return Send<AccountModuleAgingRun>(new ApiCall(ApiOperations.GetAgingRunProgress)).Value!;
		}

		///<summary>Starts the aging of all families as a window asks for it (runAging), or finds there is nothing to do. AskWhenDoneToday: without
		///Force first; when aging of all families already finished today, funcAskRunAnyway is asked (given the day of the last aging) and a Yes runs
		///it again with Force. SkipWhenDoneToday: without Force (aging done today is enough). Always: with Force (the figures changed, as after
		///finance or late charges). Returns the run to follow (it may have ended already), or null when nothing is to be done.</summary>
		public static AccountModuleAgingRun? StartAging(AgingRunWhen agingRunWhen,Func<DateOnly?,bool> funcAskRunAnyway) {
			AccountModuleAgingRun accountModuleAgingRun=RunAging(isForce:agingRunWhen==AgingRunWhen.Always);
			if(agingRunWhen!=AgingRunWhen.Always && accountModuleAgingRun.AlreadyToday && IsAgingRunEnded(accountModuleAgingRun)) {
				if(agingRunWhen==AgingRunWhen.SkipWhenDoneToday || !funcAskRunAnyway(accountModuleAgingRun.DateLastAging)) {
					return null;
				}
				accountModuleAgingRun=RunAging(isForce:true);
			}
			return accountModuleAgingRun;
		}

		///<summary>Whether an aging run has ended (Succeeded, Failed, Cancelled or None).</summary>
		public static bool IsAgingRunEnded(AccountModuleAgingRun accountModuleAgingRun) {
			return accountModuleAgingRun.State!="Queued" && accountModuleAgingRun.State!="Running";
		}

		///<summary>Polls getAgingRunProgress every pollInterval until the run ends, telling actionProgress each answer; on a background thread only.
		///Returns the last answer. A cancelled token stops the waiting, not the run (the API's aging run is not cancelled by the program).</summary>
		public static AccountModuleAgingRun WaitForAgingRun(AccountModuleAgingRun accountModuleAgingRun,Action<AccountModuleAgingRun>? actionProgress,
			TimeSpan pollInterval,System.Threading.CancellationToken cancellationToken)
		{
			actionProgress?.Invoke(accountModuleAgingRun);
			while(!IsAgingRunEnded(accountModuleAgingRun)) {
				if(cancellationToken.IsCancellationRequested || cancellationToken.WaitHandle.WaitOne(pollInterval)) {
					break;
				}
				accountModuleAgingRun=GetAgingRunProgress();
				actionProgress?.Invoke(accountModuleAgingRun);
			}
			return accountModuleAgingRun;
		}

		///<summary>The text for an aging run that did not succeed, for the user. Empty when it succeeded. The run's details are in the workflow's
		///runs (Workflow, Runs).</summary>
		public static string GetAgingRunFailureText(AccountModuleAgingRun accountModuleAgingRun) {
			switch(accountModuleAgingRun.State) {
				case "Succeeded":
					return "";
				case "PartlySucceeded":
					return Lans.g("ApiStatements","Aging finished, but some families could not be aged. The workflow's run shows which.");
				case "Cancelled":
					return Lans.g("ApiStatements","The aging run was cancelled.");
				case "None":
					return Lans.g("ApiStatements","Aging has not run.");
				default:
					return Lans.g("ApiStatements","The aging run failed. The workflow's run shows why.");
			}
		}
		#endregion Aging

		#region Statement runs
		///<summary>createBillingStatements (Billing Options, Create List): a run that makes the statements of these options. Answers at once.</summary>
		public static WorkflowStatementRun CreateBillingStatements(WorkflowStatementBillingOptions workflowStatementBillingOptions) {
			return SendNew<WorkflowStatementRun>(new object(),new ApiCall(ApiOperations.CreateBillingStatements) { Body=workflowStatementBillingOptions }).Value!;
		}

		///<summary>Whether sendStatements itself writes to the Audit Trail that these go electronically for all dates: it does for one without a first date.</summary>
		public static bool IsAllDatesLogged(IEnumerable<DbStatement> enumerableStatements) {
			return enumerableStatements.Any(x => x.Mode_==StatementMode.Electronic && x.DateRangeFrom.Year<1880);
		}

		///<summary>sendStatements (Billing List, Send): a run that sends each statement by its mode. Answers at once.</summary>
		public static WorkflowStatementRun SendStatements(IReadOnlyList<long> listStatementNums) {
			if(listStatementNums.Count==0 || listStatementNums.Count>MaxStatementsPerSend) {
				throw new ArgumentException("Between 1 and "+MaxStatementsPerSend+" statements are sent at once.",nameof(listStatementNums));
			}
			return SendNew<WorkflowStatementRun>(new object(),new ApiCall(ApiOperations.SendStatements) {
				Body=new SendStatementsRequest { StatementNums=listStatementNums.ToList() } }).Value!;
		}

		///<summary>getStatementRun: the run's progress and results.</summary>
		public static WorkflowStatementRun GetStatementRun(long runNum) {
			return Send<WorkflowStatementRun>(new ApiCall(ApiOperations.GetStatementRun) { PathValues=PathRun(runNum) }).Value!;
		}

		///<summary>Whether a statement run has ended (Succeeded, PartlySucceeded, Failed or Cancelled).</summary>
		public static bool IsRunEnded(WorkflowStatementRun workflowStatementRun) {
			return workflowStatementRun.State!="Queued" && workflowStatementRun.State!="Running";
		}

		///<summary>A run that cannot be read this many times one after the other is no longer watched; it goes on in the API.</summary>
		private const int COUNT_READS_FAILED_MAX=20;

		///<summary>Polls getStatementRun every pollInterval until the run ends, telling actionProgress each answer; on a background thread only. A
		///cancelled token asks the API to cancel the run (cancelWorkflowRun: it stops between statements, what it did stays done) and returns the run
		///as it is then (it may still be at its last statement), without telling actionProgress. An OperationCanceledException of actionProgress is the same: the progress window stops its action
		///that way, and without this the run went on. A read or a cancel without an answer is tried again; throws ApiException when none comes for a while.</summary>
		public static WorkflowStatementRun WaitForRun(WorkflowStatementRun workflowStatementRun,Action<WorkflowStatementRun>? actionProgress,
			TimeSpan pollInterval,System.Threading.CancellationToken cancellationToken)
		{
			int countReadsFailed=0;
			while(true) {
				bool isCancelled=cancellationToken.IsCancellationRequested;
				if(!isCancelled) {
					try {
						actionProgress?.Invoke(workflowStatementRun);
					}
					catch(OperationCanceledException) {
						isCancelled=true;
					}
				}
				if(IsRunEnded(workflowStatementRun)) {
					return workflowStatementRun;
				}
				if(isCancelled || cancellationToken.WaitHandle.WaitOne(pollInterval)) {
					return CancelAndRead(workflowStatementRun.RunNum,pollInterval);
				}
				try {
					workflowStatementRun=GetStatementRun(workflowStatementRun.RunNum);
					countReadsFailed=0;
				}
				catch(ApiException ex) when(IsServerAway(ex) && ++countReadsFailed<COUNT_READS_FAILED_MAX) {
					//asked again: the run goes on in the API
				}
			}
		}

		private static bool IsServerAway(ApiException apiException) {
			return apiException is ApiUnavailableException || apiException.Status>=500;
		}

		///<summary>Nobody else stops a run whose window is closed, so the cancel is tried until it is answered.</summary>
		private static WorkflowStatementRun CancelAndRead(long runNum,TimeSpan pollInterval) {
			int countFailed=0;
			bool isAsked=false;
			while(true) {
				try {
					if(!isAsked) {
						CancelRun(runNum);
						isAsked=true;
					}
					WorkflowStatementRun workflowStatementRun=GetStatementRun(runNum);
					if(IsRunEnded(workflowStatementRun)) {
						return workflowStatementRun;
					}
					System.Threading.Thread.Sleep(pollInterval);//it ends the statement it is at
					return GetStatementRun(runNum);
				}
				catch(ApiException ex) when(!isAsked && ex.Status==409) {
					isAsked=true;//it has ended: just before the cancel, or by an earlier try whose answer was lost
				}
				catch(ApiException ex) when(IsServerAway(ex) && ++countFailed<COUNT_READS_FAILED_MAX) {
					System.Threading.Thread.Sleep(pollInterval);
				}
			}
		}

		///<summary>cancelWorkflowRun: the run stops between statements; what it did stays done.</summary>
		public static void CancelRun(long runNum) {
			Send<WorkflowRun>(new ApiCall(ApiOperations.CancelWorkflowRun) { PathValues=PathRun(runNum) });
		}

		///<summary>getStatementRunFile: an electronic statement file the run kept for the program to save.</summary>
		public static byte[] GetRunFile(long runNum,long fileNum) {
			return ReadMedia(new ApiCall(ApiOperations.GetStatementRunFile) {
				PathValues=new Dictionary<string,long> { { "RunNum",runNum },{ "FileNum",fileNum } } },MediaXml);
		}
		#endregion Statement runs

		#region Print batches
		public static WorkflowStatementMailing GetMailing(long mailingNum) {
			return Send<WorkflowStatementMailing>(new ApiCall(ApiOperations.GetStatementMailing) { PathValues=PathMailing(mailingNum) }).Value!;
		}

		///<summary>listStatementMailings: the print batches waiting to be printed or mailed, newest first; every page of them. timeout: of each call.</summary>
		public static List<WorkflowStatementMailing> ListMailingsWaiting(TimeSpan? timeout=null) {
			List<WorkflowStatementMailing> listMailings=new List<WorkflowStatementMailing>();
			int offset=0;
			while(true) {
				ApiCall apiCall=new ApiCall(ApiOperations.ListStatementMailings) { Timeout=timeout };
				if(offset>0) {
					apiCall.Query=new[] { new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)) };
				}
				WorkflowStatementMailingList workflowStatementMailingList=Send<WorkflowStatementMailingList>(apiCall).Value!;
				listMailings.AddRange(workflowStatementMailingList.Items.Where(x => x!=null && !listMailings.Exists(y => y.MailingNum==x.MailingNum)).ToList());//one that moved between two pages is there once
				if(workflowStatementMailingList.Next==null || workflowStatementMailingList.Items.Count==0) {
					return listMailings;
				}
				offset+=workflowStatementMailingList.Items.Count;
			}
		}

		///<summary>getStatementMailingDocument: the batch's PDF, every statement on a new sheet; or only those of listStatementNums.</summary>
		public static byte[] GetMailingDocument(long mailingNum,IReadOnlyList<long>? listStatementNums=null) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetStatementMailingDocument) { PathValues=PathMailing(mailingNum),Timeout=TimeSpan.FromSeconds(300) };
			if(listStatementNums!=null && listStatementNums.Count>0) {
				apiCall.Query=new[] { new KeyValuePair<string,string>("StatementNums",
					string.Join(",",listStatementNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))) };
			}
			return ReadMedia(apiCall,MediaPdf);
		}

		///<summary>The key of an action on a print batch (opms-stmtmail{MailingNum}-Printed): a batch is printed or cancelled once, so a retry after a
		///dropped connection replays the first answer.</summary>
		public static string MakeMailingKey(long mailingNum,string action) {
			return "opms-stmtmail"+mailingNum.ToString(CultureInfo.InvariantCulture)+"-"+action;
		}

		///<summary>markStatementMailingPrinted: the batch's statements become sent.</summary>
		public static WorkflowStatementMailing MarkMailingPrinted(long mailingNum) {
			return Send<WorkflowStatementMailing>(new ApiCall(ApiOperations.MarkStatementMailingPrinted) { PathValues=PathMailing(mailingNum),
				IdempotencyKey=MakeMailingKey(mailingNum,"Printed") }).Value!;
		}

		///<summary>cancelStatementMailing: the batch will not be printed; its statements stay unsent in the Billing List.</summary>
		public static WorkflowStatementMailing CancelMailing(long mailingNum,string reason) {
			return Send<WorkflowStatementMailing>(new ApiCall(ApiOperations.CancelStatementMailing) { PathValues=PathMailing(mailingNum),
				IdempotencyKey=MakeMailingKey(mailingNum,"Cancel"),Body=new CancelStatementMailingRequest { Reason=reason } }).Value!;
		}
		#endregion Print batches

		#region Mapping
		///<summary>The program's statement from the API's.</summary>
		public static DbStatement ToDb(Statement statement) {
			DbStatement statementDb=new DbStatement();
			statementDb.StatementNum=statement.StatementNum??0;
			statementDb.PatNum=statement.PatNum??0;
			statementDb.SuperFamily=statement.SuperFamily??0;
			statementDb.DateSent=FromDate(statement.DateSent);
			statementDb.DateRangeFrom=FromDate(statement.DateRangeFrom);
			statementDb.DateRangeTo=FromDate(statement.DateRangeTo);
			statementDb.Note=statement.Note??"";
			statementDb.NoteBold=statement.NoteBold??"";
			statementDb.Mode_=ParseEnum(statement.Mode,StatementMode.Mail);
			statementDb.HidePayment=statement.HidePayment??false;
			statementDb.SinglePatient=statement.SinglePatient??false;
			statementDb.Intermingled=statement.Intermingled??false;
			statementDb.IsSent=statement.IsSent??false;
			statementDb.DocNum=statement.DocNum??0;
			statementDb.DateTStamp=PracticeClock.FromApi(statement.DateTStamp);
			statementDb.IsReceipt=statement.IsReceipt??false;
			statementDb.IsInvoice=statement.IsInvoice??false;
			statementDb.IsInvoiceCopy=statement.IsInvoiceCopy??false;
			statementDb.EmailSubject=statement.EmailSubject??"";
			statementDb.EmailBody=statement.EmailBody??"";
			statementDb.StatementType=ParseEnum(statement.StatementType,StmtType.NotSet);
			statementDb.SmsSendStatus=ParseEnum(statement.SmsSendStatus,AutoCommStatus.DoNotSend);
			statementDb.LimitedCustomFamily=ParseEnum(statement.LimitedCustomFamily,EnumLimitedCustomFamily.None);
			statementDb.ShowTransSinceBalZero=statement.ShowTransSinceBalZero??false;
			statementDb.IsServiceDateView=statement.IsServiceDateView??false;
			CopyComputed(statement,statementDb);
			statementDb.ShortGUID="";
			statementDb.StatementURL="";
			statementDb.StatementShortURL="";
			return statementDb;
		}

		///<summary>The values the API computes (balances, the invoice's adjustment total) into the program's statement.</summary>
		private static void CopyComputed(Statement statement,DbStatement statementDb,bool isSinceBalZero=false) {
			if(isSinceBalZero) {
				statementDb.DateRangeFrom=statement.DateRangeFrom?.ToDateTime(TimeOnly.MinValue)??statementDb.DateRangeFrom;
			}
			statementDb.IsBalValid=statement.IsBalValid??statementDb.IsBalValid;
			statementDb.InsEst=statement.InsEst==null ? statementDb.InsEst : (double)statement.InsEst.Value;
			statementDb.BalTotal=statement.BalTotal==null ? statementDb.BalTotal : (double)statement.BalTotal.Value;
		}

		public static T ParseEnum<T>(string? value,T valueDefault) where T:struct,Enum {
			return value!=null && Enum.TryParse(value,false,out T result) && Enum.IsDefined(typeof(T),result) ? result : valueDefault;
		}

		///<summary>A date for the API: none (null) before 1880, as the program's blank dates.</summary>
		public static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		public static DateTime FromDate(DateOnly? date) {
			return date==null ? DateTime.MinValue : date.Value.ToDateTime(TimeOnly.MinValue);
		}
		#endregion Mapping
	}

	///<summary>SP-STMT: when a window runs the aging of all families (ApiStatements.StartAging).</summary>
	public enum AgingRunWhen {
		///<summary>Asks "Run anyway?" when aging already finished today (A/R Manager, Billing).</summary>
		AskWhenDoneToday,
		///<summary>Aging done today is enough (Finance Charges and Late Charges as they open).</summary>
		SkipWhenDoneToday,
		///<summary>Always runs (after finance or late charges were added or undone).</summary>
		Always,
	}
}
