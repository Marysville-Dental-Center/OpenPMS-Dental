// READS-RD6 (docs/port-notes/READS-RD6.md, part 2; docs/specs/api-reads.md, section 15): getClaimEdit from a stand-in, over the rows of a scratch database; and claims there that have something of everything
// Edit Claim shows. The facts of the answer are read here by themselves, not by the program's own reading of the window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	///<summary>What the API knows of one claim.</summary>
	internal sealed class ClaimEditFacts {
		public B.Claim Claim=new B.Claim();
		public string ETag="\"claim-1\"";
		public List<(B.ClaimAttach claimAttach,string? imgType)> Attachments=new List<(B.ClaimAttach,string?)>();
		///<summary>The claim's own, in the window's order; the total payments last.</summary>
		public List<B.ClaimProc> ClaimProcs=new List<B.ClaimProc>();
		public List<B.ClaimProc> OtherClaimProcs=new List<B.ClaimProc>();
		public List<B.Procedure> Procedures=new List<B.Procedure>();
		public List<B.PatPlan> PatPlans=new List<B.PatPlan>();
		public List<B.InsSub> InsSubs=new List<B.InsSub>();
		public List<B.InsPlan> InsPlans=new List<B.InsPlan>();
		public List<B.Patient> People=new List<B.Patient>();
		public List<B.ClaimPayment> Payments=new List<B.ClaimPayment>();
		public List<long> ClaimPaymentNumsWithEob=new List<long>();
		public List<B.ClaimTracking> Trackings=new List<B.ClaimTracking>();
		public List<B.ClaimValCodeLog> ValueCodes=new List<B.ClaimValCodeLog>();
		public B.ClaimCondCodeLog? ConditionCodes;
		public List<string> MissingTeeth=new List<string>();
		public List<B.PayPlan> PayPlans=new List<B.PayPlan>();
		public List<B.Procedure> SeatProcedures=new List<B.Procedure>();
		public List<B.Claim> MedicalEobClaims=new List<B.Claim>();
		public List<B.EobAttach> EobAttaches=new List<B.EobAttach>();
		public bool HasPreAuthEob;
		public bool IsPlanGone;
		public long? HqClearinghouseNum;
		public bool IsAttachmentSendAllowed;
		public ClearinghouseDelivery? Delivery;
		///<summary>"": the answer does not have it yet.</summary>
		public string DeliveryState="";
		///<summary>Null: as the program prepares it. "": withheld from this user.</summary>
		public string? ClaimIdentifierPrepared;
		public ClaimLegacySend? LegacySend;
		public ClaimSeatHold? SeatHold;
		///<summary>Left out of the answer, as "Claim.ETag" or "Payments".</summary>
		public string PartMissing="";

		private static JsonObject ToJson<T>(T row) where T:B.TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		private static JsonArray ToArray<T>(IEnumerable<T> listRows) where T:B.TableBase {
			return ScreenPractice.ToArray(listRows.Select(ToJson));
		}

		private static JsonArray ToFacts(IEnumerable<object> listFacts) {
			return ScreenPractice.ToArray(listFacts.Select(ScreenPractice.ToNode));
		}

		private static string? ToDate(DateTime dateTime) {
			return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		public JsonObject ToAnswer(string parts) {
			JsonObject jsonObjectClaim=ToJson(Claim);
			jsonObjectClaim["ETag"]=ETag;
			jsonObjectClaim["SeatHold"]=SeatHold==null ? null : ScreenPractice.ToNode(SeatHold);
			jsonObjectClaim["LegacySend"]=LegacySend==null ? null : ScreenPractice.ToNode(LegacySend);
			JsonObject jsonObject=new JsonObject {
				["ClaimNum"]=Claim.ClaimNum,["PatNum"]=Claim.PatNum,["Covers"]=new JsonArray(Claim.PatNum),["Claim"]=jsonObjectClaim,["IsPlanGone"]=IsPlanGone,["HasPreAuthEob"]=HasPreAuthEob,
				["Attachments"]=ScreenPractice.ToArray(Attachments.Select(x => { JsonObject jsonObjectAttach=ToJson(x.claimAttach);jsonObjectAttach["ImgType"]=x.imgType;return jsonObjectAttach; })),
				["ClaimProcs"]=ToArray(ClaimProcs),["OtherClaimProcs"]=ToArray(OtherClaimProcs),["Procedures"]=ToArray(Procedures),
				["PatPlans"]=ToArray(PatPlans),["InvalidPatPlans"]=new JsonArray(),["InsSubs"]=ToArray(InsSubs),["InsPlans"]=ToArray(InsPlans),
				["People"]=ToFacts(People.Select(x => new ClaimWindowPerson { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred })),
				["Payments"]=ToFacts(Payments.Select(x => new ClaimEditDataPaymentsItem { ClaimPaymentNum=x.ClaimPaymentNum,CheckDate=DateOnly.FromDateTime(x.CheckDate),CheckNum=x.CheckNum,BankBranch=x.BankBranch,
					Note=x.Note,PayType=x.PayType,IsPartial=x.IsPartial,HasEob=ClaimPaymentNumsWithEob.Contains(x.ClaimPaymentNum),InsPayAmt=(decimal)ClaimProcs.Where(y => y.ClaimPaymentNum==x.ClaimPaymentNum).Sum(y => y.InsPayAmt) })),
				["Trackings"]=ToArray(Trackings),["ValueCodes"]=ToArray(ValueCodes),["ConditionCodes"]=ConditionCodes==null ? null : ToJson(ConditionCodes),
				["MissingTeeth"]=new JsonArray(MissingTeeth.Select(x => (JsonNode)x!).ToArray()),
				["ExtractedTeeth"]=ToFacts(Procedures.Where(x => x.ProcStatus==B.ProcStat.EO).Select(x => new ClaimEditDataExtractedTeethItem { ToothNum=x.ToothNum,ProcDate=DateOnly.FromDateTime(x.ProcDate) })),
				["Sending"]=ScreenPractice.ToNode(new ClaimEditSending { NoSendElect="CanSend",CanSendElect=true,Ordinal=1,HqClearinghouseNum=HqClearinghouseNum,ClearinghouseNum=HqClearinghouseNum,
					IsAttachmentSendAllowed=IsAttachmentSendAllowed }),
				["Delivery"]=Delivery==null ? null : ScreenPractice.ToNode(Delivery),["EraEtransNums"]=new JsonArray(),
				["Totals"]=new JsonObject(),
			};
			string prepared=ClaimIdentifierPrepared??B.PrefC.GetString(B.PrefName.ClaimIdPrefix).Replace("[PatNum]",Claim.PatNum.ToString(CultureInfo.InvariantCulture))+Claim.ClaimNum.ToString(CultureInfo.InvariantCulture);
			jsonObject["PreparedClaimIdentifier"]=prepared=="" ? null : prepared;
			jsonObject["IsPreparedClaimIdentifierWithheld"]=prepared=="";
			jsonObject["DeliveryState"]=DeliveryState!="" ? DeliveryState : Delivery==null ? "NotThroughApi" : "Known";
			foreach(string part in parts.Split(',',StringSplitOptions.RemoveEmptyEntries)) {
				jsonObject[part]=part switch {
					"PaymentEntry" => new JsonObject { ["PayPlans"]=ToArray(PayPlans),["BlueBookClaimProcNums"]=new JsonArray() },
					"OrthoBanding" => new JsonObject { ["ClaimNum"]=null },
					"SeatProcedures" => ToFacts(SeatProcedures.Select(x => new { x.ProcNum,ProcDate=ToDate(x.ProcDate),CodeNum=(long?)x.CodeNum,x.ToothNum,x.ToothRange,ProvNum=(long?)x.ProvNum })),
					"MedicalEob" => new JsonObject { ["DentalClaims"]=ToFacts(MedicalEobClaims.Select(x => new { x.ClaimNum,DateService=ToDate(x.DateService),CarrierName="Fictional Dental" })),
						["EobAttaches"]=ToFacts(EobAttaches.Select(x => new { x.EobAttachNum,x.FileName })) },
					_ => throw new InvalidOperationException("The specification has no part "+part+"."),
				};
			}
			if(PartMissing!="") {
				Microsoft.VisualStudio.TestTools.UnitTesting.Assert.IsTrue(PartMissing.StartsWith("Claim.",StringComparison.Ordinal) ? jsonObjectClaim.Remove(PartMissing.Substring(6)) : jsonObject.Remove(PartMissing),PartMissing);
			}
			return jsonObject;
		}
	}

	///<summary>getClaimEdit. FuncGetFacts: null for a claim that does not exist.</summary>
	internal sealed class ClaimEditPractice:ScreenPractice {
		public Func<long,ClaimEditFacts?> FuncGetFacts;
		///<summary>Who has a claim open for editing; null: nobody.</summary>
		public volatile ClaimLockHolder? Holder;
		///<summary>The caller.</summary>
		public long UserNumMe;
		public volatile bool IsLockDown;
		///<summary>The user may see the claim and not change it.</summary>
		public volatile bool IsLockRefused;
		///<summary>While set, taking a claim waits for it.</summary>
		public volatile System.Threading.ManualResetEventSlim? HoldTake;
		///<summary>"Take MACHINE" and so on.</summary>
		public readonly List<string> ListLockCalls=new List<string>();

		internal sealed class ClaimLockHolder {
			public long LockNum;
			public long UserNum;
			public string ComputerName="";
		}

		public ClaimEditPractice(FakeApiServer fakeApiServer,Func<long,ClaimEditFacts?> funcGetFacts):base(fakeApiServer) {
			FuncGetFacts=funcGetFacts;
			Func<RecordedRequest,FakeRawAnswer?>? funcRaw=fakeApiServer.FuncRaw;
			fakeApiServer.FuncRaw=x => x.Method=="POST" && x.PathAndQuery.EndsWith("EditLock",StringComparison.Ordinal) ? AnswerLock(x) : funcRaw!(x);
		}

		private JsonObject MakeLock(long claimNum) {
			ClaimLockHolder? holder=Holder;
			return new JsonObject { ["ClaimNum"]=claimNum,["KeepSeconds"]=60,["FreeMinutes"]=5,["Holder"]=holder==null ? null : new JsonObject { ["LockNum"]=holder.LockNum,["UserNum"]=holder.UserNum,["UserName"]="Synthetic",
				["ComputerName"]=holder.ComputerName,["DateTimeTaken"]="2026-12-28T10:42:00+00:00" } };
		}

		private FakeRawAnswer AnswerLock(RecordedRequest recordedRequest) {
			string[] arrayPath=recordedRequest.PathAndQuery.Split('/');
			string what=arrayPath[5].Replace("EditLock","",StringComparison.Ordinal);
			string computerName=(string?)(recordedRequest.Body=="" ? null : JsonNode.Parse(recordedRequest.Body)!["ComputerName"])??"";
			lock(ListLockCalls) {
				ListLockCalls.Add((what+" "+computerName).Trim());
			}
			if(what=="Take") {
				HoldTake?.Wait(TimeSpan.FromSeconds(20));
			}
			if(IsLockDown) {
				return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":503}") };
			}
			if(IsLockRefused) {
				return new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not allowed.\",\"status\":403,\"code\":\"permission_denied\"}") };
			}
			bool isMine=Holder!=null && Holder.UserNum==UserNumMe && Holder.ComputerName==computerName;
			JsonObject jsonObject;
			if(what=="Release") {
				jsonObject=new JsonObject { ["Released"]=MakeLock(1)["Holder"]?.DeepClone() };
				Holder=null;
			}
			else {
				if(what=="Take" && Holder==null) {
					Holder=new ClaimLockHolder { LockNum=1,UserNum=UserNumMe,ComputerName=computerName };
					isMine=true;
				}
				else if(what=="GiveBack" && isMine) {
					Holder=null;
					isMine=false;
				}
				jsonObject=MakeLock(long.Parse(arrayPath[4],CultureInfo.InvariantCulture));
				jsonObject["IsMine"]=isMine;
			}
			return new FakeRawAnswer { Status=200,Body=System.Text.Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
		}

		public static string PathOf(long claimNum) {
			return "/api/v1/claims/"+claimNum.ToString(CultureInfo.InvariantCulture)+"/Edit";
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith("/api/v1/claims/",StringComparison.Ordinal) && (path.EndsWith("/Edit",StringComparison.Ordinal) || path.EndsWith("/EditLock",StringComparison.Ordinal));
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			if(path.EndsWith("/EditLock",StringComparison.Ordinal)) {
				return MakeLock(long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture));
			}
			return FuncGetFacts(long.Parse(path=="" ? dictQuery["ClaimNum"] : path.Split('/')[4],CultureInfo.InvariantCulture))?.ToAnswer(dictQuery.GetValueOrDefault("Parts",""));
		}
	}

	///<summary>Beside FamilyDb: claims of its Anna, who has two coverages, the first of somebody of another family.</summary>
	internal sealed class ClaimEditDb {
		public FamilyDb Family=null!;
		///<summary>Sent, one procedure paid with a check, one not received, a total payment, attachments, codes, a status history.</summary>
		public long ClaimNumSent;
		///<summary>To the second coverage, for the same procedures, waiting to be sent.</summary>
		public long ClaimNumSecond;
		public long ClaimNumPreAuth;
		public string PatientNote="Sample claim note";

		public static ClaimEditDb Fill() {
			ClaimEditDb claimEditDb=new ClaimEditDb { Family=FamilyDb.Fill() };
			claimEditDb.FillAll();
			return claimEditDb;
		}

		private void FillAll() {
			B.Patient anna=Family.Anna;
			List<B.PatPlan> listPatPlans=B.PatPlans.Refresh(anna.PatNum);
			List<B.InsSub> listInsSubs=listPatPlans.Select(x => B.InsSubs.GetOne(x.InsSubNum)).ToList();
			long defNumProcCat=B.Defs.GetDefsForCategory(B.DefCat.ProcCodeCats,true)[0].DefNum;
			List<B.Procedure> listProcedures=new List<B.Procedure>();
			foreach((string code,string tooth,double fee,B.ProcStat procStat) in new[] { ("D2391","3",180d,B.ProcStat.C),("D2740","14",1100d,B.ProcStat.C),("D4341","",240d,B.ProcStat.TP) }) {
				long codeNum=Crud.ProcedureCodeCrud.Insert(new B.ProcedureCode { ProcCode=code,Descript="Example "+code,AbbrDesc=code,ProcCat=defNumProcCat });
				B.Procedure procedure=new B.Procedure { PatNum=anna.PatNum,CodeNum=codeNum,ProcStatus=procStat,ProcDate=new DateTime(2026,11,3).AddDays(listProcedures.Count),ProvNum=anna.PriProv,ProcFee=fee,ToothNum=tooth,
					UnitQty=1,Surf=code=="D2391" ? "O" : "" };
				procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
				listProcedures.Add(procedure);
			}
			B.Cache.Refresh(B.InvalidType.ProcCodes);
			long AddClaim(string claimType,string claimStatus,int ordinal,Action<B.Claim>? action=null) {
				B.Claim claim=new B.Claim { PatNum=anna.PatNum,DateService=new DateTime(2026,11,3),ClaimType=claimType,ClaimStatus=claimStatus,PlanNum=listInsSubs[ordinal-1].PlanNum,InsSubNum=listInsSubs[ordinal-1].InsSubNum,
					ProvTreat=anna.PriProv,ProvBill=anna.PriProv,PatRelat=listPatPlans[ordinal-1].Relationship,ClaimForm=B.PrefC.GetLong(B.PrefName.DefaultClaimForm),SecDateEntry=new DateTime(2026,11,4),
					SecDateTEdit=new DateTime(2026,11,5,9,30,0) };
				action?.Invoke(claim);
				return Crud.ClaimCrud.Insert(claim);
			}
			long AddRow(long claimNum,int ordinal,B.Procedure? procedure,B.ClaimProcStatus claimProcStatus,byte lineNumber,double insPayEst,double insPayAmt,long claimPaymentNum=0) {
				return Crud.ClaimProcCrud.Insert(new B.ClaimProc { ClaimNum=claimNum,PatNum=anna.PatNum,ProcNum=procedure?.ProcNum??0,PlanNum=listInsSubs[ordinal-1].PlanNum,InsSubNum=listInsSubs[ordinal-1].InsSubNum,
					ProvNum=anna.PriProv,Status=claimProcStatus,LineNumber=lineNumber,FeeBilled=procedure?.ProcFee??0,CodeSent=procedure==null ? "" : B.ProcedureCodes.GetStringProcCode(procedure.CodeNum),InsPayEst=insPayEst,
					InsPayAmt=insPayAmt,ProcDate=procedure?.ProcDate??new DateTime(2026,11,3),DateCP=new DateTime(2026,11,20),DateEntry=claimPaymentNum==0 ? DateTime.MinValue : new DateTime(2026,11,20),ClaimPaymentNum=claimPaymentNum,
					DedApplied=procedure!=null && lineNumber==1 ? 50 : 0,WriteOff=procedure!=null && lineNumber==1 ? 12.5 : 0,AllowedOverride=-1,PercentOverride=-1,CopayAmt=-1,CopayOverride=-1,DedEstOverride=-1,
					InsEstTotalOverride=-1,PaidOtherInsOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1,Percentage=80,Remarks=lineNumber==1 ? "Sample remark" : "",SecDateTEdit=new DateTime(2026,11,20,8,0,0) });
			}
			ClaimNumSent=AddClaim("P","S",1,x => {
				x.DateSent=new DateTime(2026,11,5);x.DateSentOrig=new DateTime(2026,11,5);x.PlanNum2=listInsSubs[1].PlanNum;x.InsSubNum2=listInsSubs[1].InsSubNum;x.PatRelat2=B.Relat.Self;
				x.ClaimNote=PatientNote;x.ReasonUnderPaid="Sample reason";x.PriorAuthorizationNumber="PA-1";x.PreAuthString="PD-2";x.IsProsthesis="I";x.AttachedFlags="Mail,Note";x.AttachmentID="NEA-0001";
				x.Radiographs=2;x.AttachedImages=3;x.AttachedModels=1;x.AccidentRelated="A";x.AccidentDate=new DateTime(2026,9,30);x.AccidentST="WA";x.Narrative="Sample narrative";x.ClaimIdentifier=anna.PatNum+"/S1";
				x.InsPayEst=700;x.InsPayAmt=140;x.DedApplied=50;x.WriteOff=12.5;x.ClaimFee=1280;x.ShareOfCost=5; });
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,11,20),CheckAmt=140,CheckNum="1001",BankBranch="98-1",Note="Sample check note",CarrierName="Fictional Dental",
				PayType=B.Defs.GetDefsForCategory(B.DefCat.InsurancePaymentType,true)[0].DefNum,DateIssued=new DateTime(2026,11,18) };
			claimPayment.ClaimPaymentNum=Crud.ClaimPaymentCrud.Insert(claimPayment);
			AddRow(ClaimNumSent,1,listProcedures[1],B.ClaimProcStatus.NotReceived,2,560,0);//the lines are not in the order of their numbers
			AddRow(ClaimNumSent,1,listProcedures[0],B.ClaimProcStatus.Received,1,104,130,claimPayment.ClaimPaymentNum);
			AddRow(ClaimNumSent,1,null,B.ClaimProcStatus.Received,0,0,10,claimPayment.ClaimPaymentNum);
			ClaimNumSecond=AddClaim("S","W",2,x => x.ClaimNote="Second");
			AddRow(ClaimNumSecond,2,listProcedures[0],B.ClaimProcStatus.NotReceived,1,20,0);
			AddRow(ClaimNumSecond,2,listProcedures[1],B.ClaimProcStatus.NotReceived,2,30,0);
			ClaimNumPreAuth=AddClaim("PreAuth","W",1);
			AddRow(ClaimNumPreAuth,1,listProcedures[2],B.ClaimProcStatus.Preauth,1,190,0);
			AddRow(0,2,listProcedures[2],B.ClaimProcStatus.Estimate,0,15,0);
			foreach((string name,int number) in new[] { ("xray.jpg",1),("chart.pdf",2) }) {
				Crud.ClaimAttachCrud.Insert(new B.ClaimAttach { ClaimNum=ClaimNumSent,DisplayedFileName="Sample "+name,ActualFileName=name,ImageReferenceId=number });
			}
			long defNumTracking=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.ClaimCustomTracking,ItemName="Sample status",ItemValue="" });
			B.Cache.Refresh(B.InvalidType.Defs);
			Crud.ClaimTrackingCrud.Insert(new B.ClaimTracking { ClaimNum=ClaimNumSent,TrackingType=B.ClaimTrackingType.StatusHistory,UserNum=B.Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum,
				DateTimeEntry=new DateTime(2026,11,21,10,15,0),Note="Sample tracking note",TrackingDefNum=defNumTracking });
			Crud.ClaimValCodeLogCrud.Insert(new B.ClaimValCodeLog { ClaimNum=ClaimNumSent,ClaimField="FL39",ValCode="80",ValAmount=25,Ordinal=0 });
			Crud.ClaimCondCodeLogCrud.Insert(new B.ClaimCondCodeLog { ClaimNum=ClaimNumSent,Code0="17",Code1="",Code2="",Code3="",Code4="",Code5="",Code6="",Code7="",Code8="",Code9="",Code10="" });
			Crud.ToothInitialCrud.Insert(new B.ToothInitial { PatNum=anna.PatNum,ToothNum="17",InitialType=B.ToothInitialType.Missing });
		}

		///<summary>As the database has it now, while the program still reads it there.</summary>
		public ClaimEditFacts GetFacts(long claimNum) {
			ClaimEditFacts claimEditFacts=new ClaimEditFacts { Claim=Crud.ClaimCrud.SelectOne(claimNum) };
			B.Claim claim=claimEditFacts.Claim;
			long clearinghouseNum=B.Clearinghouses.AutomateClearinghouseHqSelection(Crud.CarrierCrud.SelectOne(Crud.InsPlanCrud.SelectOne(claim.PlanNum).CarrierNum).ElectID,claim.MedType);
			claimEditFacts.HqClearinghouseNum=clearinghouseNum==0 ? (long?)null : clearinghouseNum;
			claimEditFacts.IsAttachmentSendAllowed=clearinghouseNum!=0 && Crud.ClearinghouseCrud.SelectOne(clearinghouseNum).IsAttachmentSendAllowed;
			List<B.ClaimProc> listClaimProcs=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE PatNum="+claim.PatNum);
			claimEditFacts.ClaimProcs=listClaimProcs.Where(x => x.ClaimNum==claimNum).OrderBy(x => x.ProcNum==0).ThenBy(x => x.LineNumber).ToList();
			List<long> listProcNums=claimEditFacts.ClaimProcs.Select(x => x.ProcNum).Where(x => x!=0).ToList();
			claimEditFacts.OtherClaimProcs=listClaimProcs.FindAll(x => x.ClaimNum!=claimNum && listProcNums.Contains(x.ProcNum));
			claimEditFacts.Procedures=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE PatNum="+claim.PatNum+" ORDER BY ProcNum").FindAll(x => listProcNums.Contains(x.ProcNum));
			claimEditFacts.PatPlans=Crud.PatPlanCrud.SelectMany("SELECT * FROM patplan WHERE PatNum="+claim.PatNum+" ORDER BY Ordinal");
			claimEditFacts.InsSubs=claimEditFacts.PatPlans.Select(x => x.InsSubNum).Append(claim.InsSubNum).Append(claim.InsSubNum2).Where(x => x!=0).Distinct().Select(x => Crud.InsSubCrud.SelectOne(x)).ToList();
			claimEditFacts.InsPlans=claimEditFacts.InsSubs.Select(x => Crud.InsPlanCrud.SelectOne(x.PlanNum)).ToList();
			claimEditFacts.People=new[] { claim.PatNum }.Concat(claimEditFacts.InsSubs.Select(x => x.Subscriber)).Distinct().Select(x => Crud.PatientCrud.SelectOne(x)).ToList();
			claimEditFacts.Payments=claimEditFacts.ClaimProcs.Select(x => x.ClaimPaymentNum).Where(x => x!=0).Distinct().Select(x => Crud.ClaimPaymentCrud.SelectOne(x)).ToList();
			claimEditFacts.ClaimPaymentNumsWithEob=B.ClaimPayments.GetClaimPaymentsWithEobAttach(claimEditFacts.Payments.Select(x => x.ClaimPaymentNum).ToList()).Select(x => x.ClaimPaymentNum).ToList();
			claimEditFacts.Attachments=Crud.ClaimAttachCrud.SelectMany("SELECT * FROM claimattach WHERE ClaimNum="+claimNum).Select(x => (x,(string?)null)).ToList();
			claimEditFacts.Trackings=Crud.ClaimTrackingCrud.SelectMany("SELECT * FROM claimtracking WHERE ClaimNum="+claimNum+" ORDER BY DateTimeEntry");
			claimEditFacts.ValueCodes=Crud.ClaimValCodeLogCrud.SelectMany("SELECT * FROM claimvalcodelog WHERE ClaimNum="+claimNum);
			claimEditFacts.ConditionCodes=Crud.ClaimCondCodeLogCrud.SelectMany("SELECT * FROM claimcondcodelog WHERE ClaimNum="+claimNum).FirstOrDefault();
			claimEditFacts.MissingTeeth=Crud.ToothInitialCrud.SelectMany("SELECT * FROM toothinitial WHERE PatNum="+claim.PatNum).Select(x => x.ToothNum).ToList();
			return claimEditFacts;
		}
	}
}
