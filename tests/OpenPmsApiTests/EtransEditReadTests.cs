// READS-RD6 (docs/port-notes/READS-RD6.md, section 20): Edit Transaction, a claim status response, and Edit Claim's History over the OpenPMS API, compared with the same windows read from the scratch
// database; and a note that is saved with the version it was read with. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Claim=OpenPmsDentalBusiness.Claim;
using Crud=OpenPmsDentalBusiness.Crud;
using Etrans=OpenPmsDentalBusiness.Etrans;
using EtransMessageText=OpenPmsDentalBusiness.EtransMessageText;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EtransEditReadTests {
		private const string TEXT_277="ISA*00*          *00*          *ZZ*EXAMPLEPAYER   *ZZ*EXAMPLEOFFICE  *261210*1200*^*00501*000000277*0*T*:~GS*HN*EXAMPLEPAYER*EXAMPLEOFFICE*20261210*1200*277*X*005010X214~"
			+"ST*277*0001*005010X214~BHT*0085*08*SYN277CA*20261210*1200*TH~HL*1**20*1~NM1*PR*2*EXAMPLE DENTAL PLAN*****PI*EX001~TRN*1*SYN277TRN~DTP*050*D8*20261210~DTP*009*D8*20261210~HL*2*1*21*1~"
			+"NM1*41*2*EXAMPLE DENTAL OFFICE*****46*EX0001~TRN*2*SYNBATCH~STC*A1:19*20261210*WQ*1~QTY*90*1~QTY*AA*0~AMT*YU*1~AMT*YY*0~HL*3*2*19*1~NM1*85*2*EXAMPLE DENTAL OFFICE*****XX*1234567893~"
			+"HL*4*3*PT~NM1*QC*1*EXAMPLETON*PAT****MI*S-100~TRN*2*SYNC1~STC*A2:20*20261210*WQ*100.00~DTP*472*D8*20261103~SE*25*0001~GE*1*277~IEA*1*000000277~";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ClaimEditDb _claimEditDb=null!;
		///<summary>Of the claim that was sent, with an acknowledgement; of a claim that is gone; a report with an ERA that is not listed; a claim status response.</summary>
		private static long _etransNumSent;
		private static long _etransNumAck;
		private static long _etransNumGone;
		private static long _etransNumReport;
		private static long _etransNum277;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsEtransEdit").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_claimEditDb=ClaimEditDb.Fill();
			Add(EtransType.ClaimPrinted,_claimEditDb.ClaimNumSent,"",9,"Printed before");
			_etransNumAck=Add(EtransType.Acknowledge_997,0,"Sample acknowledgement\r\nSecond line",11,"Ack note");
			_etransNumSent=Add(EtransType.ClaimSent,_claimEditDb.ClaimNumSent,"Sample message\r\nREF*SY*900112222~",10,"Sent note",_etransNumAck);
			_etransNumGone=Add(EtransType.ClaimSent,999999,"Sample message",12,"",888888);
			_etransNumReport=Add(EtransType.TextReport,0,EraRig.MESSAGE,13,"Report note");
			_etransNum277=Add(EtransType.StatusNotify_277,0,TEXT_277,14,"");
		}

		private static long Add(EtransType etransType,long claimNum,string text,int hour,string note,long ackEtransNum=0) {
			long etransMessageTextNum=text=="" ? 0 : Crud.EtransMessageTextCrud.Insert(new EtransMessageText { MessageText=text });
			long etransNum=Crud.EtransCrud.Insert(new Etrans { Etype=etransType,ClaimNum=claimNum,DateTimeTrans=new DateTime(2026,11,5,hour,15,0),EtransMessageTextNum=etransMessageTextNum,Note=note,AckEtransNum=ackEtransNum,
				PatNum=claimNum==0 ? 0 : _claimEditDb.Family.Anna.PatNum,BatchNumber=7,TransSetNum=3,AckCode=ackEtransNum==0 ? "" : "A",TranSetId835="",CarrierNameRaw="",PatientNameRaw="" });
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans="+POut.DateT(new DateTime(2026,11,5,hour,15,0))+" WHERE EtransNum="+POut.Long(etransNum));//an insert takes the server's own time
			return etransNum;
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}
		#endregion The practice

		#region The rig
		private sealed class EtransPractice:ScreenPractice {
			private readonly Dictionary<long,JsonObject> _dictAnswers=new Dictionary<long,JsonObject>();
			///<summary>"number|If-Match|note".</summary>
			public readonly List<string> ListNotes=new List<string>();
			public volatile bool IsNoteRefused;
			public volatile bool IsPrintRefused;

			public EtransPractice(FakeApiServer fakeApiServer,Dictionary<long,JsonObject> dictAnswers):base(fakeApiServer) {
				_dictAnswers=dictAnswers;
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=fakeApiServer.FuncRaw;
				fakeApiServer.FuncRaw=x => AnswerOther(x)??funcRaw!(x);
			}

			///<summary>While the program still reads the database.</summary>
			public static Dictionary<long,JsonObject> ReadAnswers() {
				JsonObject MakeText(Etrans etrans) {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Etrans>(),etrans);
					jsonObject["ETag"]="\"etrans-"+etrans.EtransNum+"\"";
					jsonObject["MessageText"]=etrans.EtransMessageTextNum==0 ? "" : Crud.EtransMessageTextCrud.SelectOne(etrans.EtransMessageTextNum).MessageText;//as it is stored
					return jsonObject;
				}
				return Crud.EtransCrud.SelectMany("SELECT * FROM etrans").ToDictionary(x => x.EtransNum,x => {
					Etrans? etransAck=x.AckEtransNum==0 ? null : Etranss.GetEtrans(x.AckEtransNum);
					Claim? claim=x.ClaimNum==0 ? null : Crud.ClaimCrud.SelectOne(x.ClaimNum);
					return new JsonObject { ["Etrans"]=MakeText(x),["Ack"]=etransAck==null ? null : MakeText(etransAck),["IsClaimGone"]=x.ClaimNum!=0 && claim==null,
						["Claim"]=claim==null ? null : new JsonObject { ["ClaimNum"]=claim.ClaimNum,["DateService"]=claim.DateService.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
							["CarrierName"]=Crud.CarrierCrud.SelectOne(Crud.InsPlanCrud.SelectOne(claim.PlanNum).CarrierNum).CarrierName },
						["BenefitAnswer"]=null,["HasErasNotListed"]=Etranss.HasErasNotListed(x,EtransMessageTexts.GetMessageText(x.EtransMessageTextNum)),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() } };
				});
			}

			private FakeRawAnswer? AnswerOther(RecordedRequest recordedRequest) {
				string[] arrayParts=recordedRequest.PathAndQuery.Split('?');
				if(recordedRequest.Method=="GET" && arrayParts[0]=="/api/v1/etranss") {
					List<long> listClaimNums=ReadQuery(arrayParts[1])["ClaimNums"].Split(',').Select(x => long.Parse(x,CultureInfo.InvariantCulture)).ToList();
					return new FakeRawAnswer { Status=200,Body=Encoding.UTF8.GetBytes(new JsonObject { ["Items"]=new JsonArray(_dictAnswers.Values.Select(x => x["Etrans"]!.AsObject())
						.Where(x => listClaimNums.Contains((long?)x["ClaimNum"]??0)).Select(x => (JsonNode)x.DeepClone()).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-01T09:00:00Z" }.ToJsonString()) };
				}
				if(IsPrintRefused && arrayParts.Length>1 && arrayParts[1]=="ForPrint=true") {
					return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not entered.\",\"status\":503,\"code\":\"audit_unavailable\"}") };
				}
				if(recordedRequest.Method!="POST" || !arrayParts[0].EndsWith("/Note",StringComparison.Ordinal)) {
					return null;
				}
				if(IsNoteRefused) {
					return new FakeRawAnswer { Status=412,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"It was changed meanwhile.\",\"status\":412}") };
				}
				long etransNum=long.Parse(arrayParts[0].Split('/')[4],CultureInfo.InvariantCulture);
				ListNotes.Add(etransNum+"|"+recordedRequest.GetHeader("If-Match")+"|"+JsonNode.Parse(recordedRequest.Body)!["Note"]);
				return new FakeRawAnswer { Status=200,Body=Encoding.UTF8.GetBytes("{\"EtransNum\":"+etransNum+"}"),DictHeaders=new Dictionary<string,string> { ["ETag"]="\"new-"+etransNum+"\"" } };
			}

			public void Remove(long etransNum) => _dictAnswers.Remove(etransNum);

			protected override bool IsOfScreen(string path) => path.StartsWith("/api/v1/etranss/",StringComparison.Ordinal) && path.EndsWith("/Edit",StringComparison.Ordinal);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				return _dictAnswers.TryGetValue(long.Parse(path.Split('/')[4],CultureInfo.InvariantCulture),out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
			}
		}

		private sealed class EtransWindowRig:ClaimWindowRig {
			public EtransPractice? Practice;

			public EtransWindowRig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Dictionary<long,JsonObject> dictAnswers=EtransPractice.ReadAnswers();
					Route(x => Practice=new EtransPractice(x,dictAnswers));
				}
				SignIn();
			}

			public T Open<T>(T form,long etransNum,string control) where T:Form {
				Etrans etrans=IsApi ? new Etrans { EtransNum=etransNum } : Etranss.GetEtrans(etransNum);
				typeof(T).GetField("EtransCur")!.SetValue(form,etrans);
				ShowAway(form);
				WaitUntil(() => WindowRig.Get<Control>(form,control).Text!="","the transaction");
				Pump(300);//what is read behind the window
				return form;
			}
		}

		private static void SetText(Form form,string control,string text) {
			WindowRig.Get<Control>(form,control).Text=text;
		}
		#endregion The rig

		///<summary>Sent with an acknowledgement; its claim and its acknowledgement gone; a report with an ERA that is not among them.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void EditTransaction_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
			List<Bitmap>[] arrayBitmaps=new[] { new List<Bitmap>(),new List<Bitmap>() };
			List<string> listMessages=WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					foreach(long etransNum in new[] { _etransNumSent,_etransNumGone,_etransNumReport }) {
						using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi);
						etransWindowRig.Open(new FormEtransEdit(),etransNum,"textDateTimeTrans");
						etransWindowRig.Draw().Dispose();//the first picture of a process can differ from its own second one
						arrayTexts[isApi ? 1 : 0].Add(etransWindowRig.GetText());
						arrayBitmaps[isApi ? 1 : 0].Add(etransWindowRig.Draw());
						if(isApi) {
							CollectionAssert.AreEqual(new[] { "GET /etranss/"+etransNum+"/Edit" },etransWindowRig.TakeCalls());
						}
					}
				}
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			for(int i=0;i<3;i++) {
				Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i],"Window "+i);
				Assert.AreEqual("",ClaimWindowRig.Compare(arrayBitmaps[0][i],arrayBitmaps[1][i]),"Window "+i);
			}
			//That it is no comparison of nothing
			foreach(string text in new[] { "Fictional Dental","Ack note","Second line","Sent note" }) {
				StringAssert.Contains(arrayTexts[1][0],text);
			}
			StringAssert.Contains(arrayTexts[1][1],"999999");
			StringAssert.Contains(arrayTexts[1][2],"This file holds insurance payments (ERAs) that were not listed.");
			arrayBitmaps.SelectMany(x => x).ToList().ForEach(x => x.Dispose());
		}

		[TestMethod]
		[Timeout(180000)]
		public void AClaimStatusResponse_LooksTheSame() {
			string[] arrayTexts=new string[2];
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi);
					etransWindowRig.Open(new FormEtrans277Edit(),_etransNum277,"textReceiptDate");
					arrayTexts[isApi ? 1 : 0]=etransWindowRig.WindowShown!.Text+"\n"+etransWindowRig.GetText();
				}
			});
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			StringAssert.Contains(arrayTexts[1],"EXAMPLETON");
		}

		///<summary>Every answer of the file, each with its own status, day and amount, also where two are about one claim identifier.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClaimStatusResponse_ShowsEachAnswerAsItCame() {
			static string Status(string claimIdentifier,string category,string amount,string day) => "HL*4*3*PT~NM1*QC*1*EXAMPLETON*PAT****MI*S-100~TRN*2*"+claimIdentifier+"~STC*"+category+":20*20261210*WQ*"+amount+"~DTP*472*D8*"+day+"~";
			int idxStatuses=TEXT_277.IndexOf("HL*4*",StringComparison.Ordinal);
			int idxSet=TEXT_277.IndexOf("ST*277*",StringComparison.Ordinal);
			int idxEnd=TEXT_277.IndexOf("SE*",StringComparison.Ordinal);
			int idxTrailer=TEXT_277.IndexOf("GE*",StringComparison.Ordinal);
			string text=TEXT_277.Substring(0,idxStatuses)+Status("SYNC1","A2","100.00","20261103")+Status("SYNC1","A7","50.00","20261104")+Status("SYNC2","P1","20.00","20261301")+"SE*25*0001~"
				+TEXT_277.Substring(idxSet,idxStatuses-idxSet).Replace("EXAMPLE DENTAL PLAN","SECOND SAMPLE PLAN").Replace("DTP*050*D8*20261210","DTP*050*D8*20261211")+Status("SYNC3","A2","30.00","20261105")+Status("SYNC4","Z9","40.00","20261105")+Status("SYNC5","F2","60.00","20261105")
				+TEXT_277.Substring(idxEnd,idxTrailer-idxEnd)+TEXT_277.Substring(idxTrailer);
			long etransNum=Add(EtransType.StatusNotify_277,0,text,15,"");
			string shown="";
			WindowRig.Run(() => {
				using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
				etransWindowRig.Open(new FormEtrans277Edit(),etransNum,"textReceiptDate");
				shown=etransWindowRig.WindowShown!.Text+"\n"+etransWindowRig.GetText();
			});
			string Day(int day) => new DateTime(2026,11,day).ToShortDateString();
			StringAssert.Contains(shown,Day(3)+" | "+Day(3)+" | 100.00 | Accepted |");
			StringAssert.Contains(shown,Day(4)+" | "+Day(4)+" | 50.00 | Rejected |");
			StringAssert.Contains(shown,"20261301 | 20261301 | 20.00 | Pending |");
			StringAssert.Contains(shown,Day(5)+" | "+Day(5)+" | 30.00 | Accepted |");
			StringAssert.Contains(shown,Day(5)+" | "+Day(5)+" | 40.00 | Z9 |");
			StringAssert.Contains(shown,Day(5)+" | "+Day(5)+" | 60.00 | Denied |");
			StringAssert.Contains(shown,"textAmountAccepted: 190.00 ","The denied one counts as accepted.");
			StringAssert.Contains(shown,"textAmountRejected: 50.00 ");
			StringAssert.Contains(shown,"textQuantityAccepted: 3 ");
			StringAssert.Contains(shown,"Payor EXAMPLE DENTAL PLAN, Payor SECOND SAMPLE PLAN\n");
			StringAssert.Contains(shown,"textReceiptDate: Several ");
			StringAssert.Contains(shown,"textProcessDate: "+new DateTime(2026,12,10).ToShortDateString()+" ");
		}

		///<summary>Only what was changed, each with the version it was read with; and a change of somebody else is not written over.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANote_IsSavedWithItsVersion_AndOnlyWhenChanged() {
			List<string> listMessages=WindowRig.Run(() => {
				try {
					foreach(string changed in new[] { "","Ack","Both","Refused" }) {
						using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
						ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
						ApiClaims.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;//the kit's; without it a save finds no API, and only a message says so
						FormEtransEdit formEtransEdit=etransWindowRig.Open(new FormEtransEdit(),_etransNumSent,"textDateTimeTrans");
						if(changed!="" && changed!="Ack") {
							SetText(formEtransEdit,"textNote","Another note");
						}
						if(changed=="Ack" || changed=="Both") {
							SetText(formEtransEdit,"textAckNote","Another ack note");
						}
						etransWindowRig.Practice!.IsNoteRefused=changed=="Refused";
						WindowRig.Call(formEtransEdit,"butSave_Click");
						string sent="",ack="";
						if(changed=="Both") {
							sent=_etransNumSent+"|\"etrans-"+_etransNumSent+"\"|Another note";
						}
						if(changed=="Ack" || changed=="Both") {
							ack=_etransNumAck+"|\"etrans-"+_etransNumAck+"\"|Another ack note";
						}
						Assert.AreEqual(changed=="Refused" ? DialogResult.None : DialogResult.OK,formEtransEdit.DialogResult,changed+": a message said why it was not saved.");
						CollectionAssert.AreEqual(new[] { sent,ack }.Where(x => x!="").ToList(),etransWindowRig.Practice.ListNotes,changed+": "+string.Join(" ; ",etransWindowRig.Practice.ListNotes)+" / "+string.Join(" ; ",etransWindowRig.TakeCalls()));
					}
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
					ApiRouting.FuncIsRoutedOverride=null;
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ATransactionThatIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				foreach(Form form in new Form[] { new FormEtransEdit(),new FormEtrans277Edit() }) {
					using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
					etransWindowRig.Practice!.Remove(_etransNumSent);
					form.GetType().GetField("EtransCur")!.SetValue(form,new Etrans { EtransNum=_etransNumSent });
					form.Shown+=(sender,e) => form.Opacity=0;
					form.ShowInTaskbar=false;
					form.StartPosition=FormStartPosition.Manual;
					form.Location=new Point(-6000,0);
					Assert.AreEqual(DialogResult.Cancel,form.ShowDialog());
					form.Dispose();
				}
			},form => form is FormEtransEdit || form is FormEtrans277Edit);//they close by themselves; closed by the rig before the answer is there, one would say nothing
			Assert.AreEqual(2,listMessages.Count(x => x.Contains("could not be found",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>The message for paper is read for the print, which the API enters in the Audit Trail; without its answer nothing is printed, and that is said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AMessageForAPrint_IsReadForIt() {
			string? textPrint="",textRefused="";
			List<string> listCalls=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
				textPrint=MessageShown.ReadForPrint(() => EtransEditReads.ReadForPrint(_etransNumSent).Etrans.MessageText);
				listCalls=etransWindowRig.TakeCalls();
				etransWindowRig.Practice!.IsPrintRefused=true;
				textRefused=MessageShown.ReadForPrint(() => EtransEditReads.ReadForPrint(_etransNumSent).Etrans.MessageText);
			});
			Assert.AreEqual("Sample message\r\nREF*SY*900112222~",textPrint);
			StringAssert.Contains(string.Join(" | ",listCalls),"/etranss/"+_etransNumSent+"/Edit?ForPrint=true");
			Assert.IsNull(textRefused);
			StringAssert.Contains(listMessages.Single(),"Nothing was printed.");//the rig gives the texts of all the box's controls
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Forms","FormEtransEdit.cs");
			StringAssert.Contains(source,"printedItem=null;","One print, one line.");
		}

		///<summary>The API gives the message as it is stored: a line for each segment, as the program's own read makes it, on the screen and on paper.</summary>
		[TestMethod]
		public void AnX12Message_HasALineForEachSegment() {
			ScratchDb.Connect(_dbName);
			string messageText=EtransMessageTexts.GetMessageText(Etranss.GetEtrans(_etransNum277).EtransMessageTextNum);
			StringAssert.Contains(messageText,"~\r\nST*277");
			using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
			Assert.AreEqual(messageText,EtransEditReads.Read(_etransNum277)!.Etrans.MessageText);
		}

		///<summary>Edit Claim's History: the newest time the claim was sent or printed.</summary>
		[TestMethod]
		public void TheNewestSend_IsFound() {
			ScratchDb.Connect(_dbName);
			long etransNum=Etranss.GetHistoryOneClaim(_claimEditDb.ClaimNumSent)[0].EtransNum;
			Assert.AreEqual(_etransNumSent,etransNum);
			using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:true);
			Assert.AreEqual(etransNum,EtransEditReads.FindNewestSent(_claimEditDb.ClaimNumSent));
			Assert.AreEqual(0,EtransEditReads.FindNewestSent(_claimEditDb.ClaimNumPreAuth));
		}

		///<summary>Opt-in: OPMS_STATUS_277_GALLERY names the folder of the pictures of Claim Status Response at 100% and 150%: two answers with one claim identifier, pending, denied, a code that isn't known, and a second part from another
		///payer. The pictures from before are made in a tree without the change, where a day that is none kept the window from opening.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void Gallery_ClaimStatusResponse_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_STATUS_277_GALLERY");
			if(string.IsNullOrWhiteSpace(folder)) {
				Assert.Inconclusive("Opt-in: set OPMS_STATUS_277_GALLERY to a folder.");
			}
			Directory.CreateDirectory(folder);
			int count=3;
			string Status(string claimIdentifier,string category,string amount,string day,string lName,string fName) => "HL*"+(++count)+"*3*PT~NM1*QC*1*"+lName+"*"+fName+"****MI*S-10"+count+"~TRN*2*"+claimIdentifier+"~STC*"+category+"*20261210*WQ*"+amount
				+"~REF*1K*SAMPLE"+count+"~DTP*472*D8*"+day+"~";
			int idxStatuses=TEXT_277.IndexOf("HL*4*",StringComparison.Ordinal);
			int idxSet=TEXT_277.IndexOf("ST*277*",StringComparison.Ordinal);
			int idxTrailer=TEXT_277.IndexOf("GE*",StringComparison.Ordinal);
			string MakeText(string day) => TEXT_277.Substring(0,idxStatuses)+Status("SYNC1","A2:20","100.00","20261103","EXAMPLETON","PAT")+Status("SYNC1","A7:21","50.00",day,"EXAMPLETON","SAM")+Status("SYNC2","P1:3","240.00","20261104","SAMPLE","JO")
				+Status("SYNC3","F2:1","80.00","20261105","SAMPLE","LEE")+Status("SYNC4","Z9:0","35.00","20261105","SPECIMEN","KIM")+"SE*25*0001~"
				+TEXT_277.Substring(idxSet,idxStatuses-idxSet).Replace("EXAMPLE DENTAL PLAN","SECOND SAMPLE PLAN")+Status("SYNC5","A2:20","120.00","20261106","SPECIMEN","ALEX")+"SE*25*0001~"+TEXT_277.Substring(idxTrailer);
			long etransNum=Add(EtransType.StatusNotify_277,0,MakeText("20261104"),16,"");
			long etransNumNoDay=Add(EtransType.StatusNotify_277,0,MakeText("20261304"),17,"");
			foreach(int percent in new[] { 100,150 }) {
				foreach((long num,string name) in new[] { (etransNum,"claim-status-response"),(etransNumNoDay,"claim-status-response-a-day-that-is-none") }) {
					WindowRig.Run(() => {
						int zoomOld=ComputerPrefs.LocalComputer.Zoom;
						ComputerPrefs.LocalComputer.Zoom=percent;
						try {
							using EtransWindowRig etransWindowRig=new EtransWindowRig(isApi:false);
							FormEtrans277Edit formEtrans277Edit=new FormEtrans277Edit { EtransCur=Etranss.GetEtrans(num),StartPosition=FormStartPosition.Manual,Location=new Point(-8000,0),ShowInTaskbar=false };
							try {
								formEtrans277Edit.Show();
							}
							catch(ArgumentOutOfRangeException) when(num==etransNumNoDay) {
								return;//before the change: the day kept the window from opening
							}
							formEtrans277Edit.WindowState=FormWindowState.Normal;
							formEtrans277Edit.Bounds=new Rectangle(-8000,0,1100*percent/100,420*percent/100);
							etransWindowRig.Pump(300);
							if(num==etransNumNoDay && (formEtrans277Edit.IsDisposed || WindowRig.Get<OpenPmsDental.UI.GridOD>(formEtrans277Edit,"gridMain").ListGridRows.Count==0)) {
								return;//the same
							}
							using Bitmap bitmap=new Bitmap(formEtrans277Edit.Width,formEtrans277Edit.Height);
							formEtrans277Edit.DrawToBitmap(bitmap,new Rectangle(Point.Empty,formEtrans277Edit.Size));//the title, without what is in the window
							formEtrans277Edit.PanelClient.DrawToBitmap(bitmap,formEtrans277Edit.PanelClient.Bounds);
							Assert.AreNotEqual(0,WindowRig.Get<OpenPmsDental.UI.GridOD>(formEtrans277Edit,"gridMain").ListGridRows.Count,name);
							bitmap.Save(Path.Combine(folder,name+"-"+percent+".png"),System.Drawing.Imaging.ImageFormat.Png);
							formEtrans277Edit.Close();
						}
						finally {
							ComputerPrefs.LocalComputer.Zoom=zoomOld;
						}
					});
				}
			}
		}
	}
}
