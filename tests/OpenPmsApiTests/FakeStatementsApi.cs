// SP-STMT: the statements area and aging of the fake OpenPMS API (specification OpenPMS-Dental-API 40a9198): statements (ETag, If-Match), their
// documents and PDFs, deletes with their reasons, invoices and limited statements, late charges' statement products, e-bills (the sign-in kept,
// never answered), dunning messages, aging of one family, of some, and of all (a run that ends after a few polls), and the statement runs and
// print batches of the Statements job. In memory, synthetic data only: the PDFs are a few bytes that start with %PDF-.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeStatementsApi {
		private readonly object _lock=new object();
		private long _numLast=100;
		public Dictionary<long,Statement> DictStatements { get; }=new Dictionary<long,Statement>();
		public Dictionary<long,int> DictVersions { get; }=new Dictionary<long,int>();
		public Dictionary<long,Ebill> DictEbills { get; }=new Dictionary<long,Ebill>();
		public Dictionary<long,(string user,string password)> DictEbillCredentials { get; }=new Dictionary<long,(string,string)>();
		public Dictionary<long,Dunning> DictDunnings { get; }=new Dictionary<long,Dunning>();
		public Dictionary<long,WorkflowStatementRun> DictRuns { get; }=new Dictionary<long,WorkflowStatementRun>();
		public Dictionary<long,WorkflowStatementMailing> DictMailings { get; }=new Dictionary<long,WorkflowStatementMailing>();
		///<summary>Every request: "METHOD path?query".</summary>
		public List<string> ListRequests { get; }=new List<string>();
		///<summary>Every body the program sent, by "METHOD path".</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		///<summary>The patients whose families were aged one at a time (updateAccountAging) and in groups (updateFamiliesAging).</summary>
		public List<long> ListPatNumsAged { get; }=new List<long>();
		///<summary>Patients whose family's aging fails in updateFamiliesAging.</summary>
		public HashSet<long> HashSetAgingFails { get; }=new HashSet<long>();
		///<summary>The aging of all families: its state, and how many polls a run takes before it ends.</summary>
		public AccountModuleAgingRun AgingRun { get; set; }=new AccountModuleAgingRun { State="None" };
		public int AgingPollsToEnd { get; set; }=2;
		public int CountAgingRuns { get; private set; }
		///<summary>The patients a Create run bills (one statement each, by mode); how many polls a run takes before it ends.</summary>
		public List<(long patNum,string mode)> ListToBill { get; }=new List<(long,string)>();
		public int RunPollsToEnd { get; set; }=2;
		///<summary>Statements a Send run skips, with the reason.</summary>
		public Dictionary<long,string> DictSendSkips { get; }=new Dictionary<long,string>();
		///<summary>Electronic statements become a file kept for the program to save, instead of being sent.</summary>
		public bool IsElectronicToFile { get; set; }
		///<summary>Statements deleteStatements refuses, with the reason.</summary>
		public Dictionary<long,string> DictDeleteRefusals { get; }=new Dictionary<long,string>();
		///<summary>The deletes as asked: (statement numbers, Documents, From).</summary>
		public List<(List<long> statementNums,string documents,string from)> ListDeletes { get; }=new List<(List<long>,string,string)>();
		///<summary>UnsentOnly of each delete, as asked.</summary>
		public List<bool?> ListUnsentOnly { get; }=new List<bool?>();
		public List<long> ListDocsDetached { get; }=new List<long>();
		public List<SetStatementProdsLateChargeRequest> ListLateChargesSet { get; }=new List<SetStatementProdsLateChargeRequest>();
		public List<long> ListLateChargesCleared { get; }=new List<long>();
		public List<long> ListRunsCancelled { get; }=new List<long>();
		public List<long> ListMailingsPrinted { get; }=new List<long>();
		///<summary>Operations answered 403 (the user lacks their permission).</summary>
		public HashSet<string> HashSetForbidden { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>By operation: that many of its next requests are carried out, and the connection is cut instead of an answer.</summary>
		public Dictionary<string,int> DictNoAnswers { get; }=new Dictionary<string,int>(StringComparer.Ordinal);
		public int MailingsPerPage { get; set; }=100;
		///<summary>getStatementPdf answers 422 layout_unusable.</summary>
		public bool IsLayoutUnusable { get; set; }
		///<summary>The accounts that changed since the statement was made: the balance and the insurance estimate that the aging before a statement's document brings, by StatementNum.</summary>
		public Dictionary<long,(decimal balTotal,decimal insEst)> DictBalancesNow { get; }=new Dictionary<long,(decimal,decimal)>();
		///<summary>createStatement and createStatementDocument answer 503 aging_unavailable with this title; "" when the aging works.</summary>
		public string TitleAgingUnavailable { get; set; }="";
		///<summary>deleteStatementDocument answers 409 on_a_sheet.</summary>
		public bool IsDocumentOnASheet { get; set; }
		///<summary>The merges asked (mergePatients' bodies), and the refusal the next one gets (422 or 409 with the code), if any.</summary>
		public List<MergePatientsRequest> ListMerges { get; }=new List<MergePatientsRequest>();
		public (int status,string code)? MergeRefusal { get; set; }

		///<summary>The capabilities' part of Merge Patients: mergePatients and the feature PatientMerge on /patients.</summary>
		public static SystemPart MakeMergePart() {
			SystemPart systemPart=new SystemPart { Name="patients",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiPatientMerge.ResourcePath,Since="1.0",
				Operations=ApiPatientMerge.OperationIds.ToList(),Features=new List<string> { ApiPatientMerge.FeaturePatientMerge } });
			return systemPart;
		}

		///<summary>The capabilities' part: every operation of the area, StatementsArea on /statements, Statements and Aging on /workflow/jobs.
		///arrayFeaturesExcept leaves features out, arrayExcept operations.</summary>
		public static SystemPart MakePart(string[]? arrayFeaturesExcept=null,params string[] arrayExcept) {
			SystemPart systemPart=new SystemPart { Name="statements",Enabled=true };
			string[] arrayFeatures=arrayFeaturesExcept??Array.Empty<string>();
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiStatements.ResourcePath,Since="1.0",
				Operations=ApiStatements.OperationIds.Except(arrayExcept).ToList(),
				Features=new[] { ApiStatements.FeatureStatementsArea }.Except(arrayFeatures).ToList() });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=ApiStatements.JobsPath,Since="1.0",Operations=new List<string>(),
				Features=new[] { ApiStatements.FeatureStatements,ApiStatements.FeatureAging }.Except(arrayFeatures).ToList() });
			return systemPart;
		}

		public long NextNum() {
			lock(_lock) {
				return ++_numLast;
			}
		}

		///<summary>A statement as the API keeps it, for a test to start from.</summary>
		public Statement Add(long patNum,string mode="Mail",bool isSent=false) {
			lock(_lock) {
				long statementNum=++_numLast;
				Statement statement=new Statement { StatementNum=statementNum,PatNum=patNum,SuperFamily=0,DateSent=new DateOnly(2026,12,1),
					DateRangeFrom=new DateOnly(2026,11,1),DateRangeTo=new DateOnly(2026,12,1),Note="",NoteBold="",Mode=mode,HidePayment=false,
					SinglePatient=false,Intermingled=false,IsSent=isSent,DocNum=0,IsReceipt=false,IsInvoice=false,IsInvoiceCopy=false,EmailSubject="",
					EmailBody="",IsBalValid=true,InsEst=0,BalTotal=125.50m,StatementType="NotSet",SmsSendStatus="DoNotSend",LimitedCustomFamily="None",
					ShowTransSinceBalZero=false,IsServiceDateView=false };
				DictStatements[statementNum]=statement;
				DictVersions[statementNum]=1;
				return statement;
			}
		}

		private static string ETag(int version) {
			return "\"s"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		///<summary>A small PDF of the statements, for the tests (the program shows and prints the bytes as they come).</summary>
		public static byte[] MakePdf(string what) {
			return Encoding.ASCII.GetBytes("%PDF-1.4\n% "+what+"\n%%EOF\n");
		}

		#region Answer
		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path) {
			string query=recordedRequest.PathAndQuery.Contains('?') ? recordedRequest.PathAndQuery.Substring(recordedRequest.PathAndQuery.IndexOf('?')) : "";
			FakeAnswer fakeAnswer;
			bool isAbort=false;
			lock(_lock) {
				ListRequests.Add(method+" "+path+query);
				if(recordedRequest.Body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,recordedRequest.Body));
				}
				fakeAnswer=AnswerLocked(method,path,ParseQuery(query),recordedRequest.Body,recordedRequest.GetHeader("If-Match"));
				string operation=GetOperation(method,path.Trim('/').Split('/'));
				if(DictNoAnswers.TryGetValue(operation,out int count) && count>0) {
					DictNoAnswers[operation]=count-1;
					isAbort=true;
				}
			}
			return (fakeAnswer.Status,fakeAnswer.Body,fakeAnswer.ETag,fakeAnswer.ContentType,false,isAbort);
		}

		///<summary>Whether the path is the area's.</summary>
		public static bool IsPath(string path) {
			return path=="/patients/Merge" || path.StartsWith("/statements",StringComparison.Ordinal) || path.StartsWith("/statementprods/",StringComparison.Ordinal)
				|| path.StartsWith("/ebills",StringComparison.Ordinal) || path.StartsWith("/dunnings",StringComparison.Ordinal)
				|| path.StartsWith("/accountmodules/",StringComparison.Ordinal) || path.StartsWith("/workflow/statement",StringComparison.Ordinal)
				|| (path.StartsWith("/workflow/runs/",StringComparison.Ordinal) && path.EndsWith("/Cancel",StringComparison.Ordinal));
		}

		private FakeAnswer AnswerLocked(string method,string path,Dictionary<string,string> dictQuery,string body,string ifMatch) {
			string[] arrayParts=path.Trim('/').Split('/');
			string operation=GetOperation(method,arrayParts);
			if(HashSetForbidden.Contains(operation)) {
				return Problem(403,"forbidden","You do not have permission for this.");
			}
			if(TitleAgingUnavailable!="" && (operation=="createStatement" || operation=="createStatementDocument")) {
				return Problem(503,"aging_unavailable",TitleAgingUnavailable);
			}
			switch(operation) {
				case "mergePatients": {
					MergePatientsRequest mergePatientsRequest=JsonSerializer.Deserialize<MergePatientsRequest>(body,ApiJson.Options)!;
					ListMerges.Add(mergePatientsRequest);
					if(MergeRefusal!=null) {
						return Problem(MergeRefusal.Value.status,MergeRefusal.Value.code,"The merge was refused.");
					}
					return Json(200,new PatientMerged { PatNum=mergePatientsRequest.PatNumInto,LName="Synthetic",FName="Kept",FilesNotMoved=2 },ETag(1));
				}
				case "createStatement": {
					StatementNew statementNew=JsonSerializer.Deserialize<StatementNew>(body,ApiJson.Options)!;
					Statement statement=Add(statementNew.PatNum??0,statementNew.Mode??"Mail",statementNew.IsSent??false);
					CopyCreate(statementNew,statement);
					return Json(201,statement,ETag(1));
				}
				case "getStatement":
					return DictStatements.TryGetValue(GetNum(arrayParts,1),out Statement? statementGet) ? Json(200,statementGet,ETag(DictVersions[statementGet.StatementNum!.Value]))
						: Problem(404,"not_found","No such statement.");
				case "updateStatement": {
					long statementNum=GetNum(arrayParts,1);
					if(!DictStatements.TryGetValue(statementNum,out Statement? statement)) {
						return Problem(404,"not_found","No such statement.");
					}
					if(ifMatch!=ETag(DictVersions[statementNum])) {
						return Problem(412,"precondition_failed","The statement changed.");
					}
					StatementChange statementChange=JsonSerializer.Deserialize<StatementChange>(body,ApiJson.Options)!;
					if(body.Contains("\"DocNum\"",StringComparison.Ordinal)) {
						return Problem(422,"validation_failed","DocNum is set by the document operations.");
					}
					CopyUpdate(statementChange,body,statement);
					DictVersions[statementNum]++;
					return Json(200,statement,ETag(DictVersions[statementNum]));
				}
				case "deleteStatements": {
					DeleteStatementsRequest deleteStatementsRequest=JsonSerializer.Deserialize<DeleteStatementsRequest>(body,ApiJson.Options)!;
					ListDeletes.Add((deleteStatementsRequest.StatementNums.ToList(),deleteStatementsRequest.Documents??"WhenPermitted",deleteStatementsRequest.From??""));
					ListUnsentOnly.Add(deleteStatementsRequest.UnsentOnly);
					StatementDeleteResult statementDeleteResult=new StatementDeleteResult();
					foreach(long statementNum in deleteStatementsRequest.StatementNums) {
						if(DictDeleteRefusals.TryGetValue(statementNum,out string? reason)) {
							statementDeleteResult.NotDeleted.Add(new StatementDeleteResultNotDeletedItem { StatementNum=statementNum,Reason=reason });
							continue;
						}
						if(deleteStatementsRequest.UnsentOnly==true && DictStatements.TryGetValue(statementNum,out Statement? statementSent) && statementSent.IsSent==true) {
							statementDeleteResult.NotDeleted.Add(new StatementDeleteResultNotDeletedItem { StatementNum=statementNum,Reason="sent_meanwhile" });
							continue;
						}
						if(DictStatements.Remove(statementNum)) {
							statementDeleteResult.Deleted.Add(statementNum);
						}
					}
					return Json(200,statementDeleteResult,"");
				}
				case "detachStatementDocument": {
					long docNum=JsonSerializer.Deserialize<DetachStatementDocumentRequest>(body,ApiJson.Options)!.DocNum;
					ListDocsDetached.Add(docNum);
					foreach(Statement statement in DictStatements.Values.Where(x => x.DocNum==docNum)) {
						statement.DocNum=0;
					}
					return new FakeAnswer { Status=204 };
				}
				case "createStatementInvoice": {
					CreateStatementInvoiceRequest createStatementInvoiceRequest=JsonSerializer.Deserialize<CreateStatementInvoiceRequest>(body,ApiJson.Options)!;
					Statement statement=Add(createStatementInvoiceRequest.PatNum,"InPerson");
					statement.IsInvoice=true;
					statement.HidePayment=true;
					statement.SinglePatient=true;
					statement.SuperFamily=createStatementInvoiceRequest.SuperFamily??0;
					statement.IsServiceDateView=createStatementInvoiceRequest.IsServiceDateView;
					statement.Note="Invoice note";
					return Json(200,statement,ETag(1));
				}
				case "createLimitedStatement": {
					CreateLimitedStatementRequest createLimitedStatementRequest=JsonSerializer.Deserialize<CreateLimitedStatementRequest>(body,ApiJson.Options)!;
					Statement statement=Add(createLimitedStatementRequest.PatNum,"InPerson");
					statement.StatementType="LimitedStatement";
					statement.LimitedCustomFamily=createLimitedStatementRequest.LimitedCustomFamily??"None";
					statement.SuperFamily=createLimitedStatementRequest.SuperFamily??0;
					return Json(200,statement,ETag(1));
				}
				case "createStatementDocument": {
					if(!DictStatements.TryGetValue(GetNum(arrayParts,1),out Statement? statement)) {
						return Problem(404,"not_found","No such statement.");
					}
					if(DictBalancesNow.TryGetValue(statement.StatementNum!.Value,out (decimal balTotal,decimal insEst) balancesNow)) {
						statement.BalTotal=balancesNow.balTotal;
						statement.InsEst=balancesNow.insEst;
					}
					statement.DocNum=NextNum();
					statement.DateSent=new DateOnly(2026,12,12);
					DictVersions[statement.StatementNum!.Value]++;
					return Json(200,statement,ETag(DictVersions[statement.StatementNum!.Value]));
				}
				case "deleteStatementDocument": {
					if(!DictStatements.TryGetValue(GetNum(arrayParts,1),out Statement? statement)) {
						return Problem(404,"not_found","No such statement.");
					}
					if(IsDocumentOnASheet) {
						return Problem(409,"on_a_sheet","A sheet shows this document.");
					}
					statement.DocNum=0;
					DictVersions[statement.StatementNum!.Value]++;
					return Json(200,statement,ETag(DictVersions[statement.StatementNum!.Value]));
				}
				case "getStatementPdf": {
					if(IsLayoutUnusable) {
						return Problem(422,"layout_unusable","The statement layout cannot be drawn: the field 'logo' is an image that cannot be read.");
					}
					if(!DictStatements.ContainsKey(GetNum(arrayParts,2))) {
						return Problem(404,"not_found","No such statement.");
					}
					string fresh=dictQuery.TryGetValue("Fresh",out string? valueFresh) ? valueFresh : "false";
					return Pdf(MakePdf("statement "+arrayParts[2]+" fresh="+fresh));
				}
				case "setStatementProdsLateCharge":
					ListLateChargesSet.Add(JsonSerializer.Deserialize<SetStatementProdsLateChargeRequest>(body,ApiJson.Options)!);
					return List(new StatementProdList());
				case "clearStatementProdsLateCharge":
					ListLateChargesCleared.AddRange(JsonSerializer.Deserialize<ClearStatementProdsLateChargeRequest>(body,ApiJson.Options)!.AdjNums);
					return List(new StatementProdList());
				case "listEbills":
					return List(new EbillList { Items=DictEbills.Values.OrderBy(x => x.EbillNum).ToList() });
				case "createEbill": {
					EbillCreate ebillCreate=JsonSerializer.Deserialize<EbillCreate>(body,ApiJson.Options)!;
					Ebill ebill=new Ebill { EbillNum=NextNum(),ClinicNum=ebillCreate.ClinicNum,ClientAcctNumber=ebillCreate.ClientAcctNumber,
						PracticeAddress=ebillCreate.PracticeAddress,RemitAddress=ebillCreate.RemitAddress,HasCredentials=false };
					DictEbills[ebill.EbillNum!.Value]=ebill;
					return Json(201,ebill,ETag(1));
				}
				case "getEbill":
					return DictEbills.TryGetValue(GetNum(arrayParts,1),out Ebill? ebillGet) ? Json(200,ebillGet,ETag(1)) : Problem(404,"not_found","No such e-bill.");
				case "updateEbill": {
					if(!DictEbills.TryGetValue(GetNum(arrayParts,1),out Ebill? ebill)) {
						return Problem(404,"not_found","No such e-bill.");
					}
					EbillUpdate ebillUpdate=JsonSerializer.Deserialize<EbillUpdate>(body,ApiJson.Options)!;
					ebill.ClientAcctNumber=ebillUpdate.ClientAcctNumber??ebill.ClientAcctNumber;//the fields sent
					ebill.PracticeAddress=ebillUpdate.PracticeAddress??ebill.PracticeAddress;
					ebill.RemitAddress=ebillUpdate.RemitAddress??ebill.RemitAddress;
					return Json(200,ebill,ETag(1));
				}
				case "deleteEbill":
					DictEbills.Remove(GetNum(arrayParts,1));
					return new FakeAnswer { Status=204 };
				case "setEbillCredentials": {
					long ebillNum=GetNum(arrayParts,1);
					if(!DictEbills.TryGetValue(ebillNum,out Ebill? ebill)) {
						return Problem(404,"not_found","No such e-bill.");
					}
					SetEbillCredentialsRequest setEbillCredentialsRequest=JsonSerializer.Deserialize<SetEbillCredentialsRequest>(body,ApiJson.Options)!;
					DictEbillCredentials[ebillNum]=(setEbillCredentialsRequest.UserName??"",setEbillCredentialsRequest.Password??"");
					ebill.HasCredentials=(setEbillCredentialsRequest.UserName??"")!="" || (setEbillCredentialsRequest.Password??"")!="";
					return Json(200,ebill,"");
				}
				case "getDunning":
					return DictDunnings.TryGetValue(GetNum(arrayParts,1),out Dunning? dunningGet) ? Json(200,dunningGet,ETag(1))
						: Problem(404,"not_found","No such dunning message.");
				case "createDunning": {
					DunningCreate dunningCreate=JsonSerializer.Deserialize<DunningCreate>(body,ApiJson.Options)!;
					Dunning dunning=new Dunning { DunningNum=NextNum(),DunMessage=dunningCreate.DunMessage,BillingType=dunningCreate.BillingType,
						AgeAccount=dunningCreate.AgeAccount,InsIsPending=dunningCreate.InsIsPending,MessageBold=dunningCreate.MessageBold,
						EmailSubject=dunningCreate.EmailSubject,EmailBody=dunningCreate.EmailBody,DaysInAdvance=dunningCreate.DaysInAdvance,
						ClinicNum=dunningCreate.ClinicNum,IsSuperFamily=dunningCreate.IsSuperFamily,EmailType=dunningCreate.EmailType };
					DictDunnings[dunning.DunningNum!.Value]=dunning;
					return Json(201,dunning,ETag(1));
				}
				case "updateDunning": {
					if(!DictDunnings.TryGetValue(GetNum(arrayParts,1),out Dunning? dunning)) {
						return Problem(404,"not_found","No such dunning message.");
					}
					DunningUpdate dunningUpdate=JsonSerializer.Deserialize<DunningUpdate>(body,ApiJson.Options)!;
					dunning.DunMessage=dunningUpdate.DunMessage??dunning.DunMessage;//only the fields sent change
					dunning.MessageBold=dunningUpdate.MessageBold??dunning.MessageBold;
					dunning.BillingType=dunningUpdate.BillingType??dunning.BillingType;
					dunning.AgeAccount=dunningUpdate.AgeAccount??dunning.AgeAccount;
					return Json(200,dunning,ETag(1));
				}
				case "deleteDunning":
					DictDunnings.Remove(GetNum(arrayParts,1));
					return new FakeAnswer { Status=204 };
				case "updateAccountAging": {
					long patNum=GetNum(arrayParts,1);
					ListPatNumsAged.Add(patNum);
					return Json(200,new AccountModuleAging { PatNum=patNum,Guarantor=patNum,DateAsOf=new DateOnly(2026,12,12) },"");
				}
				case "updateFamiliesAging": {
					UpdateFamiliesAgingRequest updateFamiliesAgingRequest=JsonSerializer.Deserialize<UpdateFamiliesAgingRequest>(body,ApiJson.Options)!;
					AccountModuleAgingUpdate accountModuleAgingUpdate=new AccountModuleAgingUpdate();
					foreach(long patNum in updateFamiliesAgingRequest.PatNums) {
						if(HashSetAgingFails.Contains(patNum)) {
							accountModuleAgingUpdate.Failed.Add(patNum);
							continue;
						}
						ListPatNumsAged.Add(patNum);
						accountModuleAgingUpdate.Guarantors.Add(patNum);
					}
					return Json(200,accountModuleAgingUpdate,"");
				}
				case "runAging": {
					RunAgingRequest runAgingRequest=JsonSerializer.Deserialize<RunAgingRequest>(body,ApiJson.Options)!;
					bool isRunning=AgingRun.State=="Running" || AgingRun.State=="Queued";
					if(!isRunning && (runAgingRequest.Force==true || !AgingRun.AlreadyToday)) {
						CountAgingRuns++;
						AgingRun=new AccountModuleAgingRun { RunNum=NextNum(),JobNum=2,State="Running",FamiliesTotal=4,FamiliesDone=0,AlreadyToday=false,
							DateTimeStart=DateTimeOffset.UtcNow };
						_agingPolls=0;
					}
					return Json(200,AgingRun,"");
				}
				case "getAgingRunProgress":
					if(AgingRun.State=="Running") {
						_agingPolls++;
						AgingRun.FamiliesDone=Math.Min(AgingRun.FamiliesTotal,_agingPolls*2);
						if(_agingPolls>=AgingPollsToEnd) {
							AgingRun.State="Succeeded";
							AgingRun.FamiliesDone=AgingRun.FamiliesTotal;
							AgingRun.AlreadyToday=true;
							AgingRun.DateLastAging=new DateOnly(2026,12,12);
							AgingRun.DateTimeEnd=DateTimeOffset.UtcNow;
						}
					}
					return Json(200,AgingRun,"");
				case "createBillingStatements": {
					JsonSerializer.Deserialize<WorkflowStatementBillingOptions>(body,ApiJson.Options);
					WorkflowStatementRun workflowStatementRun=NewRun("Create");
					workflowStatementRun.StatementsTotal=ListToBill.Count;
					return Json(202,workflowStatementRun,"");
				}
				case "sendStatements": {
					SendStatementsRequest sendStatementsRequest=JsonSerializer.Deserialize<SendStatementsRequest>(body,ApiJson.Options)!;
					WorkflowStatementRun workflowStatementRun=NewRun("Send");
					workflowStatementRun.StatementsTotal=sendStatementsRequest.StatementNums.Count;
					_dictRunStatements[workflowStatementRun.RunNum]=sendStatementsRequest.StatementNums.ToList();
					return Json(202,workflowStatementRun,"");
				}
				case "getStatementRun": {
					if(!DictRuns.TryGetValue(GetNum(arrayParts,2),out WorkflowStatementRun? workflowStatementRun)) {
						return Problem(404,"not_found","No such run.");
					}
					Poll(workflowStatementRun);
					return Json(200,workflowStatementRun,"");
				}
				case "getStatementRunFile":
					return new FakeAnswer { Status=200,Body="<EISStatementFile VendorID=\"0\"><Statement/></EISStatementFile>",ContentType="application/xml" };
				case "cancelWorkflowRun": {
					long runNum=GetNum(arrayParts,2);
					ListRunsCancelled.Add(runNum);
					if(DictRuns.TryGetValue(runNum,out WorkflowStatementRun? workflowStatementRunEnded) && workflowStatementRunEnded.State!="Running" && workflowStatementRunEnded.State!="Queued") {
						return Problem(409,"run_ended","The run has ended.");
					}
					if(DictRuns.TryGetValue(runNum,out WorkflowStatementRun? workflowStatementRun) && (workflowStatementRun.State=="Running"
						|| workflowStatementRun.State=="Queued"))
					{
						workflowStatementRun.State="Cancelled";
						workflowStatementRun.Message="The run was cancelled.";
					}
					return Json(200,new WorkflowRun { RunNum=runNum,JobNum=1,State="Cancelled" },"");
				}
				case "listStatementMailings":
					int offsetMailings=dictQuery.TryGetValue("Offset",out string? valueOffset) ? int.Parse(valueOffset,CultureInfo.InvariantCulture) : 0;
					List<WorkflowStatementMailing> listMailings=DictMailings.Values.Where(x => x.State=="Waiting" || x.State=="Printed").OrderByDescending(x => x.MailingNum).ToList();
					return List(new WorkflowStatementMailingList { Items=listMailings.Skip(offsetMailings).Take(MailingsPerPage).ToList(),
						Next=listMailings.Count>offsetMailings+MailingsPerPage ? "/workflow/statementmailings?Offset="+(offsetMailings+MailingsPerPage).ToString(CultureInfo.InvariantCulture) : null });
				case "getStatementMailing":
					return DictMailings.TryGetValue(GetNum(arrayParts,2),out WorkflowStatementMailing? mailingGet) ? Json(200,mailingGet,"")
						: Problem(404,"not_found","No such print batch.");
				case "getStatementMailingDocument": {
					if(!DictMailings.TryGetValue(GetNum(arrayParts,2),out WorkflowStatementMailing? mailing)) {
						return Problem(404,"not_found","No such print batch.");
					}
					string statementNums=dictQuery.TryGetValue("StatementNums",out string? value) ? value : string.Join(",",mailing.StatementNums);
					return Pdf(MakePdf("batch "+arrayParts[2]+" statements "+statementNums));
				}
				case "markStatementMailingPrinted": {
					if(!DictMailings.TryGetValue(GetNum(arrayParts,2),out WorkflowStatementMailing? mailing)) {
						return Problem(404,"not_found","No such print batch.");
					}
					if(mailing.State=="Cancelled") {
						return Problem(409,"mailing_cancelled","The print batch was cancelled.");
					}
					mailing.State="Printed";
					ListMailingsPrinted.Add(mailing.MailingNum);
					foreach(long statementNum in mailing.StatementNums) {
						if(DictStatements.TryGetValue(statementNum,out Statement? statement)) {
							statement.IsSent=true;
						}
					}
					return Json(200,mailing,"");
				}
				case "cancelStatementMailing": {
					if(!DictMailings.TryGetValue(GetNum(arrayParts,2),out WorkflowStatementMailing? mailing)) {
						return Problem(404,"not_found","No such print batch.");
					}
					mailing.State="Cancelled";
					mailing.CancelReason=JsonSerializer.Deserialize<CancelStatementMailingRequest>(body,ApiJson.Options)?.Reason;
					return Json(200,mailing,"");
				}
			}
			return Problem(404,"not_found","No such statements path.");
		}

		private int _agingPolls;
		private readonly Dictionary<long,int> _dictRunPolls=new Dictionary<long,int>();
		private readonly Dictionary<long,List<long>> _dictRunStatements=new Dictionary<long,List<long>>();

		private WorkflowStatementRun NewRun(string kind) {
			WorkflowStatementRun workflowStatementRun=new WorkflowStatementRun { RunNum=NextNum(),JobNum=1,Kind=kind,State="Running",Step="Aging",
				DateTimeStart=DateTimeOffset.UtcNow };
			DictRuns[workflowStatementRun.RunNum]=workflowStatementRun;
			_dictRunPolls[workflowStatementRun.RunNum]=0;
			return workflowStatementRun;
		}

		///<summary>Moves a run on by one poll; it ends after RunPollsToEnd, doing what its kind does.</summary>
		private void Poll(WorkflowStatementRun workflowStatementRun) {
			if(workflowStatementRun.State!="Running") {
				return;
			}
			int polls=++_dictRunPolls[workflowStatementRun.RunNum];
			workflowStatementRun.Step=workflowStatementRun.Kind=="Create" ? "Create" : "Send";
			workflowStatementRun.StatementsDone=Math.Min(workflowStatementRun.StatementsTotal,polls);
			if(polls<RunPollsToEnd) {
				return;
			}
			workflowStatementRun.State="Succeeded";
			workflowStatementRun.Step="None";
			workflowStatementRun.StatementsDone=workflowStatementRun.StatementsTotal;
			workflowStatementRun.DateTimeEnd=DateTimeOffset.UtcNow;
			if(workflowStatementRun.Kind=="Create") {
				workflowStatementRun.StatementNumsCreated=new List<long>();
				foreach((long patNum,string mode) in ListToBill) {
					workflowStatementRun.StatementNumsCreated.Add(Add(patNum,mode).StatementNum!.Value);
				}
				workflowStatementRun.Created=ListToBill.Count;
				workflowStatementRun.CreatedByClinic=new List<WorkflowStatementRunCreatedByClinicItem> {
					new WorkflowStatementRunCreatedByClinicItem { ClinicNum=0,Created=ListToBill.Count } };
				workflowStatementRun.Message="Statements created: "+ListToBill.Count.ToString(CultureInfo.InvariantCulture);
				return;
			}
			List<long> listMail=new List<long>();
			workflowStatementRun.Files=new List<WorkflowStatementRunFilesItem>();
			foreach(long statementNum in _dictRunStatements[workflowStatementRun.RunNum]) {
				if(!DictStatements.TryGetValue(statementNum,out Statement? statement)) {
					continue;
				}
				if(DictSendSkips.TryGetValue(statementNum,out string? reason)) {
					workflowStatementRun.Skipped.Add(new WorkflowStatementRunSkippedItem { StatementNum=statementNum,PatNum=statement.PatNum??0,Reason=reason,
						Detail="Synthetic detail." });
					continue;
				}
				switch(statement.Mode) {
					case "Email":
						statement.IsSent=true;
						workflowStatementRun.Emailed++;
						break;
					case "Electronic":
						statement.IsSent=true;
						workflowStatementRun.SentElectronically++;
						if(IsElectronicToFile && workflowStatementRun.Files.Count==0) {
							workflowStatementRun.Files.Add(new WorkflowStatementRunFilesItem { FileNum=NextNum(),ClinicNum=0,FileName="Statements.xml",Statements=1 });
						}
						break;
					default:
						listMail.Add(statementNum);
						workflowStatementRun.Printed++;
						break;
				}
			}
			if(listMail.Count>0) {
				WorkflowStatementMailing mailing=new WorkflowStatementMailing { MailingNum=NextNum(),RunNum=workflowStatementRun.RunNum,State="Waiting",
					StatementNums=listMail,Pages=listMail.Count,DateTimeCreated=DateTimeOffset.UtcNow };
				DictMailings[mailing.MailingNum]=mailing;
				workflowStatementRun.MailingNum=mailing.MailingNum;
			}
			workflowStatementRun.Message="Printed="+workflowStatementRun.Printed.ToString(CultureInfo.InvariantCulture)
				+" E-mailed="+workflowStatementRun.Emailed.ToString(CultureInfo.InvariantCulture)
				+" SentElect="+workflowStatementRun.SentElectronically.ToString(CultureInfo.InvariantCulture);
			if(workflowStatementRun.Skipped.Count>0) {
				workflowStatementRun.State="PartlySucceeded";
			}
		}

		///<summary>The operation of a request, from its method and path (the specification's).</summary>
		private static string GetOperation(string method,string[] arrayParts) {
			string first=arrayParts[0];
			int count=arrayParts.Length;
			string last=arrayParts[count-1];
			switch(first) {
				case "patients":
					return "mergePatients";
				case "statements":
					if(count==1) {
						return "createStatement";
					}
					if(count==2) {
						switch(last) {
							case "Delete": return "deleteStatements";
							case "DetachDocument": return "detachStatementDocument";
							case "Invoice": return "createStatementInvoice";
							case "Limited": return "createLimitedStatement";
						}
						return method=="GET" ? "getStatement" : (method=="PUT" ? "updateStatement" : "deleteStatement");
					}
					return last=="Document" ? "createStatementDocument" : "deleteStatementDocument";
				case "statementprods":
					return last=="LateCharge" ? "setStatementProdsLateCharge" : "clearStatementProdsLateCharge";
				case "ebills":
					if(count==1) {
						return method=="GET" ? "listEbills" : "createEbill";
					}
					if(last=="Credentials") {
						return "setEbillCredentials";
					}
					return method=="GET" ? "getEbill" : (method=="PUT" ? "updateEbill" : "deleteEbill");
				case "dunnings":
					return method=="GET" ? "getDunning" : (method=="POST" ? "createDunning" : (method=="PUT" ? "updateDunning" : "deleteDunning"));
				case "accountmodules":
					if(last=="RunAging") {
						return method=="POST" ? "runAging" : "getAgingRunProgress";
					}
					return count==2 ? "updateFamiliesAging" : "updateAccountAging";
				case "workflow":
					switch(arrayParts[1]) {
						case "statements":
							if(last=="Create") {
								return "createBillingStatements";
							}
							return last=="Send" ? "sendStatements" : "getStatementPdf";
						case "statementruns":
							return count==3 ? "getStatementRun" : "getStatementRunFile";
						case "statementmailings":
							if(count==2) {
								return "listStatementMailings";
							}
							if(count==3) {
								return "getStatementMailing";
							}
							switch(last) {
								case "document": return "getStatementMailingDocument";
								case "MarkPrinted": return "markStatementMailingPrinted";
								case "MarkMailed": return "markStatementMailingMailed";
								default: return "cancelStatementMailing";
							}
						case "runs":
							return "cancelWorkflowRun";
					}
					break;
			}
			return "";
		}

		private static void CopyCreate(StatementNew statementNew,Statement statement) {
			statement.SuperFamily=statementNew.SuperFamily??0;
			statement.DateSent=statementNew.DateSent;
			statement.DateRangeFrom=statementNew.DateRangeFrom;
			statement.DateRangeTo=statementNew.DateRangeTo;
			statement.Note=statementNew.Note;
			statement.NoteBold=statementNew.NoteBold;
			statement.HidePayment=statementNew.HidePayment;
			statement.SinglePatient=statementNew.SinglePatient;
			statement.Intermingled=statementNew.Intermingled;
			statement.IsReceipt=statementNew.IsReceipt;
			statement.IsInvoice=statementNew.IsInvoice;
			statement.IsInvoiceCopy=statementNew.IsInvoiceCopy;
			statement.EmailSubject=statementNew.EmailSubject;
			statement.EmailBody=statementNew.EmailBody;
			statement.StatementType=statementNew.StatementType;
			statement.SmsSendStatus=statementNew.SmsSendStatus;
			statement.LimitedCustomFamily=statementNew.LimitedCustomFamily;
			statement.ShowTransSinceBalZero=statementNew.ShowTransSinceBalZero;
			statement.IsServiceDateView=statementNew.IsServiceDateView;
		}

		///<summary>Only the fields sent change, as the operation says.</summary>
		private static void CopyUpdate(StatementChange statementChange,string body,Statement statement) {
			foreach(string name in System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject().Select(x => x.Key.TrimEnd('_')).Where(x => x!="IsSinceBalZero")) {
				typeof(Statement).GetProperty(name)!.SetValue(statement,typeof(StatementChange).GetProperty(name)!.GetValue(statementChange));
			}
		}
		#endregion Answer

		#region Helpers
		private static long GetNum(string[] arrayParts,int index) {
			return arrayParts.Length>index && long.TryParse(arrayParts[index],NumberStyles.None,CultureInfo.InvariantCulture,out long value) ? value : 0;
		}

		private static Dictionary<string,string> ParseQuery(string query) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string pair in query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				int indexEquals=pair.IndexOf('=');
				dictQuery[Uri.UnescapeDataString(indexEquals<0 ? pair : pair.Substring(0,indexEquals))]=indexEquals<0 ? "" : Uri.UnescapeDataString(pair.Substring(indexEquals+1));
			}
			return dictQuery;
		}

		private static FakeAnswer Json(int status,object value,string eTag) {
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options),ETag=eTag };
		}

		///<summary>A list answer: the last page (Next null, which the serializer would leave out) at the server's time.</summary>
		private static FakeAnswer List(object value) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(value,value.GetType(),ApiJson.Options)!.AsObject();
			jsonObject.TryAdd("Next",null);
			jsonObject["ServerDateTime"]="2026-12-12T18:00:00Z";
			return new FakeAnswer { Status=200,Body=jsonObject.ToJsonString() };
		}

		private static FakeAnswer Pdf(byte[] bytes) {
			return new FakeAnswer { Status=200,Body=Convert.ToBase64String(bytes),ContentType="application/pdf" };
		}

		private static FakeAnswer Problem(int status,string code,string title) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-stmt-"+status,
				Detail="Synthetic detail that must never reach the log." };
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(problem,ApiJson.Options),ContentType="application/problem+json" };
		}
		#endregion Helpers
	}
}
