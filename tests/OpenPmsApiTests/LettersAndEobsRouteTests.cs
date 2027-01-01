// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.8, 3.13, 3.14 and section 11): chart letters, EOBs, school screenings and the area's maintenance checks through the
// OpenPMS API: a file goes out once with its key and fingerprint, a refusal in the program's words, a signature over the file, and that every writer of the area's tables
// asks whether the area is routed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LettersAndEobsRouteTests {
		private static readonly byte[] _arrayFile=Encoding.UTF8.GetBytes("A synthetic letter.");
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Chart letters
		private static JsonObject Letter(long docNum,bool isSigned=false,bool isState=false) {
			JsonObject letter=new JsonObject { ["DocNum"]=docNum,["PatNum"]=11,["DateCreated"]=FormsKit.ToText(_dateTime),["Description"]="Referral",["ProvNum"]=3,["UserNum"]=7,
				["FileName"]="Letter_"+docNum+".docx",["Status"]="Current",["ChartLetterHash"]=B.ChartLetters.ComputeHash(_arrayFile),["IsSigned"]=isSigned,["Signature"]="",["SigIsTopaz"]=false,["Note"]="",["ETag"]="\"e"+docNum+"\"" };
			if(isState) {
				letter["File"]="Match";
				letter["FileHash"]=B.ChartLetters.ComputeHash(_arrayFile);
				letter["Valid"]=null;
			}
			return letter;
		}

		private static B.Document DocumentOf(long docNum) {
			return new B.Document { DocNum=docNum,PatNum=11,DateCreated=_dateTime,Description="Referral",ProvNum=3,UserNum=7,FileName="Letter_"+docNum+".docx",
				ChartLetterStatus=(byte)B.EnumChartLetterStatus.Current,ChartLetterHash=B.ChartLetters.ComputeHash(_arrayFile),Signature="",Note="" };
		}

		[TestMethod]
		public void ANewLetter_IsItsRecordAndItsFile() {
			_kit.Api.Serve(ApiOperations.CreateChartLetter,call => Letter(71));
			B.Document document=B.ChartLetters.CreateLetter(new B.Patient { PatNum=11 },_arrayFile,"DOCX","Referral",3,7,_dateTime,"");
			_kit.AssertRequests("POST /documents/ChartLetters");
			CollectionAssert.AreEqual(_arrayFile,_kit.Api.ListFiles.Single().file);
			JsonObject letter=_kit.Api.ListFiles.Single().body;
			Assert.AreEqual(".docx",(string?)letter["Extension"]);
			Assert.AreEqual(64,((string)letter["Sha256"]!).Length);
			Assert.IsTrue(Guid.TryParse((string?)letter["FileKey"],out _));
			Assert.AreEqual("71 Letter_71.docx "+B.EnumChartLetterStatus.Current,document.DocNum+" "+document.FileName+" "+B.ChartLetters.GetStatus(document));
			Assert.AreEqual(_dateTime,document.DateCreated);
		}

		///<summary>The answer to a new letter was lost, and the user makes the letter again: it is the same request, so there is one letter. After an answer, also a refusal, the same
		///letter made again is a new one.</summary>
		[TestMethod]
		public void ANewLetterMadeAgainAfterALostAnswer_IsTheSameLetter() {
			_kit.Api.Serve(ApiOperations.CreateChartLetter,call => Letter(71));
			void Create(int minutesLater,string content="A synthetic letter.") {
				B.ChartLetters.CreateLetter(new B.Patient { PatNum=11 },Encoding.UTF8.GetBytes(content),".docx","Referral",3,7,_dateTime.AddMinutes(minutesLater),"");
			}
			_kit.Api.CountAnswersToLose=9;
			Assert.Throws<ApiException>(() => Create(0));
			Assert.Throws<ApiException>(() => Create(1,"Another letter."));
			_kit.Api.CountAnswersToLose=0;
			string sentFirst=_kit.Api.ListFiles[0].body.ToJsonString();
			Create(2);
			Assert.AreEqual(sentFirst,_kit.Api.ListFiles.Last().body.ToJsonString(),"as it was sent the first time, also its key and its time");
			Create(3);
			Assert.AreNotEqual(sentFirst,_kit.Api.ListFiles.Last().body.ToJsonString(),"a second letter on purpose");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"extension","Refused");
			Assert.Throws<ApiException>(() => Create(4));
			string keyRefused=(string)_kit.Api.ListFiles.Last().body["FileKey"]!;
			Create(5);
			Assert.AreNotEqual(keyRefused,(string)_kit.Api.ListFiles.Last().body["FileKey"]!);
			Create(6,"Another letter.");//nothing of this test is kept for the others
		}

		[TestMethod]
		public void ASavedEdit_IsTheNextVersion_TheSameEditHasTheSameKey_AnotherHasAnother() {
			_kit.Api.Serve(ApiOperations.SaveChartLetterVersion,call => Letter(72));
			Assert.AreEqual(72,B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },_arrayFile,7,"")!.DocNum);
			B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },_arrayFile,7,"");
			B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },Encoding.UTF8.GetBytes("Another"),7,"");
			_kit.AssertRequests("POST /documents/71/ChartLetter/Versions","POST /documents/71/ChartLetter/Versions","POST /documents/71/ChartLetter/Versions");
			List<string> listKeys=_kit.Api.ListFiles.Select(x => (string)x.body["FileKey"]!).ToList();
			Assert.AreEqual(listKeys[0],listKeys[1]);
			Assert.AreNotEqual(listKeys[0],listKeys[2]);
			_kit.Api.Serve(ApiOperations.SaveChartLetterVersion,call => Letter(71));
			Assert.IsNull(B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },_arrayFile,7,""),"the current version has these bytes");
		}

		[TestMethod]
		public void AnEditSomebodyElseCameBefore_IsRefusedInTheProgramsWords_AndAnotherUsersEditIsNotStoredAsOnesOwn() {
			_kit.Api.Serve(ApiOperations.SaveChartLetterVersion,call => Letter(72));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,ChartLetterSaves.CodeNotCurrent,"Not current");
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },_arrayFile,7,""));
			StringAssert.StartsWith(ex.Message,"This chart letter was changed or deleted by another user.");
			_kit.TakeRequests();
			ex=Assert.ThrowsExactly<ApplicationException>(() => B.ChartLetters.SaveNewVersion(DocumentOf(71),new B.Patient { PatNum=11 },_arrayFile,8,""));
			StringAssert.Contains(ex.Message,"no longer signed in");
			_kit.AssertRequests();
		}

		///<summary>A letter opened for editing in a folder of the test's own, by the user signed in (7); then the action.</summary>
		private void EditLetter(Action<B.ChartLetterEditSession> action) {
			string workingRoot=Path.Combine(Path.GetTempPath(),"opms-letters-"+Guid.NewGuid().ToString("N"));
			B.Document document=DocumentOf(71);
			document.RawBase64=Convert.ToBase64String(_arrayFile);
			B.Pref prefUsedBefore=B.Prefs.GetOne(B.PrefName.AtoZfolderUsed);//the preferences of an earlier test stay, and it may have had its images in folders
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=nameof(B.PrefName.AtoZfolderUsed),ValueString=B.POut.Int((int)B.DataStorageType.InDatabase) });
			long docNum=71;
			_kit.Api.Serve(ApiOperations.SaveChartLetterVersion,call => Letter(++docNum));
			try {
				using B.ChartLetterEditSession chartLetterEditSession=B.ChartLetterEditSession.Start(document,new B.Patient { PatNum=11 },"",7,workingRoot);
				action(chartLetterEditSession);
			}
			finally {
				B.Prefs.UpdateValueForKey(prefUsedBefore);
				if(Directory.Exists(workingRoot)) {//not when the letter could not be opened: that is the error to see
					Directory.Delete(workingRoot,recursive:true);
				}
			}
		}

		private static B.Document? SaveInTheWordProcessor(B.ChartLetterEditSession chartLetterEditSession,string text) {
			File.WriteAllText(chartLetterEditSession.WorkingFilePath,text);
			return chartLetterEditSession.CheckForChanges();
		}

		///<summary>As the program always recorded it: the version is of who opened the letter, whoever is signed in when the word processor saves.</summary>
		[TestMethod]
		public void AnEditAfterTheOpenerSignedOff_IsSentInTheirName_InASessionForThatAlone() {
			EditLetter(chartLetterEditSession => {
				Assert.AreEqual(72,SaveInTheWordProcessor(chartLetterEditSession,"Edit 1")!.DocNum);
				string authorizationSignedIn=_kit.Server.GetRequests().Single().GetHeader("Authorization");
				_kit.AssertRequests("POST /documents/71/ChartLetter/Versions");//still signed in: their own session
				B.Security.CurUser=null;
				Assert.AreEqual(73,SaveInTheWordProcessor(chartLetterEditSession,"Edit 2")!.DocNum);
				JsonObject session=JsonNode.Parse(_kit.Server.GetRequests()[0].Body)!.AsObject();
				Assert.AreEqual("Client 7",session["Method"]+" "+session["UserNum"]);
				Assert.IsTrue(session["LogSignIn"]==null,"It is no sign-in: nothing says that the user logged on.");
				Assert.AreNotEqual(authorizationSignedIn,_kit.Server.GetRequests()[1].GetHeader("Authorization"));
				_kit.AssertRequests("POST /auth/sessions","POST /documents/72/ChartLetter/Versions","POST /auth/sessions/SignOut");
				B.Security.CurUser=new B.Userod { UserNum=8,UserName="Another" };
				Assert.AreEqual(74,SaveInTheWordProcessor(chartLetterEditSession,"Edit 3")!.DocNum);
				Assert.AreEqual(7L,(long)JsonNode.Parse(_kit.Server.GetRequests()[0].Body)!["UserNum"]!);
				_kit.AssertRequests("POST /auth/sessions","POST /documents/73/ChartLetter/Versions","POST /auth/sessions/SignOut");
			});
		}

		///<summary>An edit was tried again only when the letter was saved in the word processor once more, or at the next start of the program.</summary>
		[TestMethod]
		public void AnEditWhileTheServerIsAway_IsSentAgainByItself_AndSaidOnce() {
			EditLetter(chartLetterEditSession => {
				System.Collections.Concurrent.ConcurrentQueue<B.ChartLetterVersionEventArgs> queueTold=new System.Collections.Concurrent.ConcurrentQueue<B.ChartLetterVersionEventArgs>();
				chartLetterEditSession.VersionSaved+=(sender,e) => queueTold.Enqueue(e);
				bool isAway=true;
				_kit.Server.FuncRaw=x => {
					if(!isAway) {
						return null;
					}
					return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") };
				};
				try {
					chartLetterEditSession.StartWatching(debounceMs:100,retryMs:200);
					File.WriteAllText(chartLetterEditSession.WorkingFilePath,"Edited while the server is away");
					Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => !queueTold.IsEmpty,TimeSpan.FromSeconds(60)));
					System.Threading.Thread.Sleep(1500);//several more tries
					B.ChartLetterVersionEventArgs told=queueTold.Single();
					Assert.IsTrue(told.IsTriedAgain && told.Error is ApiException);
					isAway=false;
					Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => queueTold.Count==2,TimeSpan.FromSeconds(60)),"Nobody saved the letter in the editor again.");
					Assert.AreEqual(72,queueTold.Last().DocumentNew.DocNum);
					Assert.IsFalse(queueTold.Last().IsTriedAgain);
				}
				finally {
					_kit.Server.FuncRaw=null;
				}
			});
		}

		[TestMethod]
		public void AnOpenerWhoMayNoLonger_IsRefused_TheEditIsKept_AndStaffAreToldWhere() {
			EditLetter(chartLetterEditSession => {
				string folder=Path.GetDirectoryName(chartLetterEditSession.WorkingFilePath)!;
				B.Security.CurUser=null;
				void AssertRefused(string text) {
					ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => SaveInTheWordProcessor(chartLetterEditSession,"Edited"));
					StringAssert.StartsWith(ex.Message,text);
					StringAssert.Contains(ex.Message,"kept on this computer in:\r\n"+folder+"\r\n");
					StringAssert.Contains(ex.Message,"start it again and open the patient's chart");
					Assert.AreEqual("Edited",File.ReadAllText(chartLetterEditSession.WorkingFilePath));
				}
				_kit.Server.RefuseSessionsCode="user_not_available";//hidden
				AssertRefused("The user who opened this letter may no longer use the program.");
				_kit.Server.RefuseSessionsCode="locked_out";
				AssertRefused("The user who opened this letter is locked out.");
				_kit.Server.RefuseSessionsCode="client_not_trusted_for_users";
				AssertRefused("The OpenPMS API has not registered this computer's certificate");//the computer's fault, not the user's
				_kit.AssertRequests("POST /auth/sessions","POST /auth/sessions","POST /auth/sessions");
				_kit.Server.RefuseSessionsCode="";
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not granted");
				AssertRefused("The user who opened this letter may not edit it any more");
				_kit.AssertRequests("POST /auth/sessions","POST /documents/71/ChartLetter/Versions","POST /auth/sessions/SignOut");
				Assert.AreEqual(72,chartLetterEditSession.CheckForChanges()!.DocNum,"The same edit is tried again.");
			});
		}

		///<summary>Who opened a letter is known from the sign-in of that moment alone, and nothing but a letter's version goes this way.</summary>
		[TestMethod]
		public void OnlyALettersVersion_IsSavedForSomebodyWhoSignedOff() {
			Assert.IsNotNull(ChartLetterOpener.OfSignedInUser(7));
			Assert.IsNull(ChartLetterOpener.OfSignedInUser(8));
			B.Security.CurUser=null;
			Assert.IsNull(ChartLetterOpener.OfSignedInUser(7));
			Assert.AreEqual(0,typeof(ChartLetterOpener).GetConstructors().Length);
			string folderBusiness=Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDentalBusiness");
			List<string> listFiles=Directory.GetFiles(folderBusiness,"*.cs",SearchOption.AllDirectories)
				.Where(x => Regex.IsMatch(File.ReadAllText(x),@"\bApiSession\.Open\(")).Select(x => Path.GetFileName(x)!).OrderBy(x => x,StringComparer.Ordinal).ToList();
			Assert.AreEqual("ApiConnection.cs ApiSigners.cs ChartLetterSaves.cs",string.Join(" ",listFiles));
			string source=File.ReadAllText(Path.Combine(folderBusiness,"Api","Images","ChartLetterSaves.cs"));
			Assert.AreEqual(1,Regex.Matches(source,@"\bApiSession\.Open\(").Count);
			Assert.AreEqual(2,Regex.Matches(source,@"\bSendVersion\(").Count,"private, and called by SaveNewVersion alone");
			Assert.AreEqual(1,Regex.Matches(source,@"MakeFileCall\(ApiOperations\.SaveChartLetterVersion,").Count);
			Assert.AreEqual(3,Regex.Matches(source,@"\bapiSessionOpener\b").Count,"The opener's session is opened, sends that call, and is signed out: nothing else has it.");
			StringAssert.Contains(source,"return ImagesCalls.SendFile<ChartLetter>(apiSessionOpener,apiCall);");
			StringAssert.Contains(source,"apiSessionOpener.SignOut()");
		}

		[TestMethod]
		public void Properties_SendWhatDiffers_ASignatureWithIt_AndNothingForNothing() {
			_kit.Api.Documents["/documents/71/ChartLetter"]=Letter(71,isState:true);
			_kit.Api.Serve(ApiOperations.UpdateChartLetter,call => Letter(71),call => null!);
			B.Document document=DocumentOf(71);
			Assert.IsFalse(ChartLetterSaves.Update(document,DocumentOf(71),null));
			_kit.AssertRequests();
			document.Description="Referral 2";
			string keyText=B.ChartLetters.GetSignatureKeyData(_arrayFile);
			JsonObject signature=ChartLetterSaves.ToSent(false,true,x => "AB12",null,SizeF.Empty,keyText);
			Assert.IsTrue(ChartLetterSaves.Update(document,DocumentOf(71),signature));
			FormsKit.AssertJson("{'Device':{'Signature':'AB12','KeyText':'"+keyText+"'},'Description':'Referral 2'}",_kit.GetBody());
			Assert.AreEqual("\"e71\"",_kit.Server.GetRequests().Last().GetHeader("If-Match"));
			_kit.AssertRequests("GET /documents/71/ChartLetter","PUT /documents/71/ChartLetter");
			B.Document documentStale=DocumentOf(71);
			documentStale.Description="Older";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ChartLetterSaves.Update(document,documentStale,null));
			_kit.AssertRequests("GET /documents/71/ChartLetter");
		}

		[TestMethod]
		public void Delete_AndAChangedFile_AreOneCallEach() {
			_kit.Api.Documents["/documents/71/ChartLetter"]=Letter(71,isState:true);
			_kit.Api.Serve(ApiOperations.DeleteChartLetter,call => null,call => null!);
			_kit.Api.Serve(ApiOperations.LogChartLetterMismatch,call => new JsonObject { ["Logged"]=true });
			B.Document document=DocumentOf(71);
			B.ChartLetters.Delete(document,7);
			Assert.AreEqual(B.EnumChartLetterStatus.Deleted,B.ChartLetters.GetStatus(document));
			_kit.AssertRequests("GET /documents/71/ChartLetter","DELETE /documents/71/ChartLetter");
			B.ChartLetters.LogHashMismatch(document,7);
			_kit.AssertRequests("POST /documents/71/ChartLetter/LogMismatch");
		}

		[TestMethod]
		public void AnEditFoundOnThisComputer_BecomesWhatTheApiSays() {
			string path=Path.Combine(Path.GetTempPath(),"opms-letter-"+Guid.NewGuid().ToString("N")+".docx");
			File.WriteAllBytes(path,_arrayFile);
			try {
				B.ChartLetterOrphanedEdit chartLetterOrphanedEdit=new B.ChartLetterOrphanedEdit { PatNum=11,BaseDocNum=71,WorkingFilePath=path };
				_kit.Api.Serve(ApiOperations.RecoverChartLetterEdit,call => new JsonObject { ["Result"]="SeparateLetter",["Letter"]=Letter(73) });
				Assert.AreEqual(73,B.ChartLetters.RecoverOrphanedEdit(chartLetterOrphanedEdit,new B.Patient { PatNum=11 },7,"")!.DocNum);
				JsonObject edit=_kit.Api.ListFiles.Single().body;
				Assert.AreEqual("71 .docx "+Path.GetFileNameWithoutExtension(path),edit["BaseDocNum"]+" "+edit["Extension"]+" "+edit["Title"]);
				_kit.Api.Serve(ApiOperations.RecoverChartLetterEdit,call => new JsonObject { ["Result"]="Unchanged",["Letter"]=Letter(71) });
				Assert.IsNull(B.ChartLetters.RecoverOrphanedEdit(chartLetterOrphanedEdit,new B.Patient { PatNum=11 },7,""));
			}
			finally {
				File.Delete(path);
			}
		}
		#endregion Chart letters

		#region EOBs
		[TestMethod]
		public void AnEob_IsSentWithItsFile_AndDeletedWithIt_OneInUseStays() {
			JsonObject eob=FormsKit.ToJson(new B.EobAttach { EobAttachNum=61,ClaimNumPreAuth=7,FileName="20260304_093000_61.pdf",DateTCreated=_dateTime });
			_kit.Api.Serve(ApiOperations.AttachEob,call => eob.DeepClone());
			B.EobAttach eobAttach=EobSaves.Attach(_arrayFile,".pdf",_dateTime,0,7,Guid.NewGuid());
			JsonObject body=_kit.Api.ListFiles.Single().body;
			Assert.IsNull(body["ClaimPaymentNum"]);
			Assert.AreEqual(7,(long)body["ClaimNumPreAuth"]!);
			Assert.AreEqual("20260304_093000_61.pdf",eobAttach.FileName);
			_kit.TakeRequests();
			_kit.Api.Documents["/eobattaches/61"]=eob;
			_kit.Api.Serve(ApiOperations.DeleteEobAttach,call => null,call => "/eobattaches/61");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"file_in_use","The file is in use.");
			Assert.AreEqual("file_in_use",Assert.ThrowsExactly<ApiException>(() => B.ImageStore.DeleteEobAttach(eobAttach)).Code);
			B.ImageStore.DeleteEobAttach(eobAttach);
			_kit.AssertRequests("GET /eobattaches/61","DELETE /eobattaches/61","GET /eobattaches/61","DELETE /eobattaches/61");
		}
		#endregion EOBs

		#region Screenings
		private const string _pathGroup="/screengroups/81/Whole";

		private void ServeSaveGroup() {
			_kit.Api.Serve(ApiOperations.SaveScreenGroup,call => {
				long num=(long?)call.Body["ScreenGroupNum"]??81;
				JsonObject group=_kit.Api.Documents.TryGetValue("/screengroups/"+num+"/Whole",out JsonObject? groupStored) ? groupStored.DeepClone().AsObject()
					: FormsKit.ToJson(new B.ScreenGroup { ScreenGroupNum=num });//what is not sent stays
				FormsKit.Take(group,call.Body);
				group["ScreenGroupNum"]=num;
				group["Patients"]=new JsonArray(call.Body["Patients"]!.AsArray().Select(x => {
					JsonObject patient=FormsKit.ToJson(new B.ScreenPat { ScreenPatNum=_kit.Api.NextKey(),ScreenGroupNum=num });
					FormsKit.Take(patient,x!.AsObject());
					return (JsonNode?)patient;
				}).ToArray());
				_kit.Api.Documents["/screengroups/"+num+"/Whole"]=group;
				return group.DeepClone();
			},call => call.Body["ScreenGroupNum"]==null ? "" : "/screengroups/"+call.Body["ScreenGroupNum"]+"/Whole");
		}

		///<summary>Group 81 as other computers left it.</summary>
		private void StoreGroup(params B.ScreenPat[] arrayScreenPats) {
			JsonObject group=FormsKit.ToJson(new B.ScreenGroup { ScreenGroupNum=81,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" });
			group["Patients"]=new JsonArray(arrayScreenPats.Select(x => (JsonNode?)FormsKit.ToJson(x)).ToArray());
			_kit.Api.Documents[_pathGroup]=group;
		}

		private string StoredPatients() {
			return string.Join("|",_kit.Api.Documents[_pathGroup]["Patients"]!.AsArray().Select(x => x!["ScreenPatNum"]+" "+x["PatNum"]+" "+x["PatScreenPerm"]));
		}

		private static B.ScreenPat PatientOfGroup(long screenPatNum,long patNum,B.PatScreenPerm patScreenPerm=B.PatScreenPerm.Unknown) {
			return new B.ScreenPat { ScreenPatNum=screenPatNum,ScreenGroupNum=81,PatNum=patNum,PatScreenPerm=patScreenPerm };
		}

		///<summary>The window is open with four patients. Another computer adds one, removes one and changes one. Then this window, which removed one, changed one and added one, is
		///saved: each computer's work stays, and the one that was removed elsewhere stops nothing and does not come back.</summary>
		[TestMethod]
		public void AGroupThatTwoComputersChange_KeepsWhatEachDid() {
			ServeSaveGroup();
			List<B.ScreenPat> listScreenPats=new List<B.ScreenPat> { PatientOfGroup(1,11),PatientOfGroup(2,12),PatientOfGroup(3,13),PatientOfGroup(4,14) };
			List<B.ScreenPat> listScreenPatsOld=listScreenPats.Select(x => x.Clone()).ToList();
			listScreenPats[0].PatScreenPerm=B.PatScreenPerm.Allowed;
			listScreenPats.RemoveAt(1);
			listScreenPats.Add(PatientOfGroup(0,16));
			StoreGroup(PatientOfGroup(1,11),PatientOfGroup(2,12),PatientOfGroup(4,14,B.PatScreenPerm.NoPermission),PatientOfGroup(5,15,B.PatScreenPerm.Allowed));
			B.ScreenGroup screenGroup=new B.ScreenGroup { ScreenGroupNum=81,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" };
			ScreenSaves.SaveGroup(screenGroup,screenGroup.Copy(),listScreenPats,listScreenPatsOld);
			_kit.AssertRequests("GET /screengroups/81/Whole","POST /screengroups/Save");
			B.ScreenPat screenPatNew=listScreenPats.Single(x => x.PatNum==16);
			Assert.IsTrue(screenPatNew.ScreenPatNum>5);
			Assert.AreEqual("1 11 Allowed|4 14 NoPermission|5 15 Allowed|"+screenPatNew.ScreenPatNum+" 16 Unknown",StoredPatients());
		}

		///<summary>The window sends what was changed in it. What another computer changed meanwhile stays, but for a field that both changed: the last save counts.</summary>
		[TestMethod]
		public void AGroupsFields_ThatAnotherComputerChanged_Stay() {
			ServeSaveGroup();
			StoreGroup();
			B.ScreenGroup screenGroupOld=new B.ScreenGroup { ScreenGroupNum=81,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" };
			JsonObject group=_kit.Api.Documents[_pathGroup];
			group["Description"]="Third grade";
			group["County"]="Marion";
			group["ProvNum"]=5;
			group["ProvName"]="Sample, Ann";
			B.ScreenGroup screenGroup=screenGroupOld.Copy();
			screenGroup.ProvName="Somebody else";//typed: nobody's
			screenGroup.GradeSchool="North";
			ScreenSaves.SaveGroup(screenGroup,screenGroupOld,new List<B.ScreenPat>(),new List<B.ScreenPat>());
			Assert.IsFalse(_kit.GetBody().ContainsKey("Description"));
			_kit.AssertRequests("GET /screengroups/81/Whole","POST /screengroups/Save");
			group=_kit.Api.Documents[_pathGroup];
			Assert.AreEqual("Third grade|Marion|North|Somebody else|"+(FormsKit.ToJson(new B.ScreenGroup())["ProvNum"]?.ToString()??""),
				string.Join("|",new[] { "Description","County","GradeSchool","ProvName","ProvNum" }.Select(x => group[x]?.ToString()??"")));
		}

		///<summary>The patient this window adds was added by another computer meanwhile: a patient is in a group once.</summary>
		[TestMethod]
		public void APatientThatBothComputersAdd_IsInTheGroupOnce() {
			ServeSaveGroup();
			StoreGroup(PatientOfGroup(5,15,B.PatScreenPerm.Allowed));
			List<B.ScreenPat> listScreenPats=new List<B.ScreenPat> { PatientOfGroup(0,15) };
			B.ScreenGroup screenGroup=new B.ScreenGroup { ScreenGroupNum=81,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" };
			ScreenSaves.SaveGroup(screenGroup,screenGroup.Copy(),listScreenPats,new List<B.ScreenPat>());
			Assert.AreEqual("5 15 Allowed",StoredPatients());
			Assert.AreEqual(5,listScreenPats[0].ScreenPatNum);
		}

		[TestMethod]
		public void AGroup_IsSavedWithItsPatients_AndAPatientIsAddedToWhatIsStored() {
			ServeSaveGroup();
			B.ScreenGroup screenGroup=new B.ScreenGroup { ScreenGroupNum=80,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" };
			B.ScreenGroups.Insert(screenGroup);//a copy of the last one is a new group
			Assert.AreEqual(81,screenGroup.ScreenGroupNum);
			_kit.AssertRequests("POST /screengroups/Save");
			B.ScreenPat screenPat=new B.ScreenPat { PatNum=11,ScreenGroupNum=81 };
			B.ScreenPats.Insert(screenPat);
			_kit.AssertRequests("GET /screengroups/81/Whole","POST /screengroups/Save");
			B.ScreenPat screenPat2=new B.ScreenPat { PatNum=12,ScreenGroupNum=81 };
			B.ScreenPats.Insert(screenPat2);
			Assert.AreEqual(2,_kit.GetBody()["Patients"]!.AsArray().Count);
			Assert.IsTrue(screenPat.ScreenPatNum>0 && screenPat2.ScreenPatNum>screenPat.ScreenPatNum);
		}

		[TestMethod]
		public void AGroupOrAScreeningDeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent() {
			B.ScreenGroup screenGroup=new B.ScreenGroup { ScreenGroupNum=81,Description="School",ProvName="Example",SGDate=_dateTime.Date,County="",GradeSchool="" };
			_kit.AssertSaysDeletedElsewhere("screening group",() => ScreenSaves.SaveGroup(screenGroup,screenGroup.Copy(),new List<B.ScreenPat>(),new List<B.ScreenPat>()));
			_kit.AssertSaysDeletedElsewhere("screening group",() => ScreenSaves.AddPatient(PatientOfGroup(0,16)));
			_kit.AssertSaysDeletedElsewhere("screening",() => ScreenSaves.Update(new B.Screen { ScreenNum=91,ScreenGroupNum=81,Comments="" }));
			_kit.AssertRequests("GET /screengroups/81/Whole","GET /screengroups/81/Whole","GET /screens/91");
		}

		[TestMethod]
		public void AScreening_IsAdded_Changed_Deleted_AndTakenFromItsSheet() {
			_kit.Api.Serve(ApiOperations.CreateScreen,call => {
				JsonObject screenNew=FormsKit.ToJson(new B.Screen { ScreenNum=91 });
				FormsKit.Take(screenNew,call.Body);
				return _kit.Api.Documents["/screens/91"]=screenNew;
			});
			_kit.Api.Serve(ApiOperations.UpdateScreen,call => _kit.Api.Documents["/screens/91"].DeepClone(),call => "/screens/91");
			_kit.Api.Serve(ApiOperations.DeleteScreen,call => null,call => "/screens/91");
			_kit.Api.Serve(ApiOperations.SaveScreenFromSheet,call => FormsKit.ToJson(new B.Screen { ScreenNum=92,SheetNum=(long)call.Body["SheetNum"]!,Age=8 }));
			B.Screen screen=new B.Screen { ScreenGroupNum=81,Age=7,Comments="" };
			B.Screens.Insert(screen);
			Assert.AreEqual(91,screen.ScreenNum);
			_kit.AssertRequests("POST /screens");
			screen.Age=8;
			B.Screens.Update(screen);
			FormsKit.AssertJson("{'Age':8}",_kit.GetBody());
			B.Screens.Delete(screen);
			_kit.AssertRequests("GET /screens/91","PUT /screens/91","GET /screens/91","DELETE /screens/91");
			B.Sheet sheet=new B.Sheet { SheetNum=31,SheetType=B.SheetTypeEnum.Screening,SheetFields=new List<B.SheetField>(),
				Parameters=new List<B.SheetParameter> { new B.SheetParameter(true,"ScreenGroupNum") { ParamValue=81L } } };
			Assert.AreEqual(92,B.Screens.CreateScreenFromSheet(sheet,new B.Screen { ScreenPatNum=5 }).ScreenNum);
			FormsKit.AssertJson("{'SheetNum':31,'ScreenPatNum':5}",_kit.GetBody());
		}

		///<summary>A birth date that is left out of the answers is neither cleared nor sent back; the one that the person typed is sent.</summary>
		[TestMethod]
		public void AScreeningWithoutItsBirthDate_IsSaved_AndTakenFromItsSheet() {
			static JsonObject MakeAnswer(B.Screen screenStored) {
				JsonObject jsonObject=FormsKit.ToJson(screenStored);
				jsonObject.Remove("Birthdate");
				return jsonObject;
			}
			B.Screen screen=new B.Screen { ScreenNum=93,ScreenGroupNum=81,Age=7,Comments="",Birthdate=new DateTime(2018,5,6) };
			_kit.Api.Documents["/screens/93"]=MakeAnswer(screen);
			_kit.Api.Serve(ApiOperations.UpdateScreen,call => _kit.Api.Documents["/screens/93"].DeepClone(),call => "/screens/93");
			_kit.Api.Serve(ApiOperations.SaveScreenFromSheet,call => MakeAnswer(new B.Screen { ScreenNum=93,SheetNum=31,ScreenGroupNum=81,Age=8 }));
			//Nothing changed, with and without the row that the window opened with
			B.Screens.Update(screen.Copy(),screen);
			B.Screens.Update(screen.Copy());
			_kit.AssertRequests("GET /screens/93","GET /screens/93");
			//Another change
			B.Screen screenNew=screen.Copy();
			screenNew.Comments="Changed";
			B.Screens.Update(screenNew,screen);
			FormsKit.AssertJson("{'Comments':'Changed'}",_kit.GetBody());
			//The birth date that the person typed
			screenNew=screen.Copy();
			screenNew.Birthdate=new DateTime(2018,6,7);
			B.Screens.Update(screenNew,screen);
			FormsKit.AssertJson("{'Birthdate':'2018-06-07'}",_kit.GetBody());
			//From the sheet: the row says that it does not know its birth date, and its next save has none until one is typed
			B.Sheet sheet=new B.Sheet { SheetNum=31,SheetType=B.SheetTypeEnum.Screening,SheetFields=new List<B.SheetField>(),
				Parameters=new List<B.SheetParameter> { new B.SheetParameter(true,"ScreenGroupNum") { ParamValue=81L } } };
			B.Screen screenFromSheet=B.Screens.CreateScreenFromSheet(sheet,new B.Screen { ScreenPatNum=5 });
			Assert.AreEqual((93L,8),(screenFromSheet.ScreenNum,(int)screenFromSheet.Age));
			Assert.IsTrue(ApiLeftOut.IsNotKnown(FormTables.Get<B.Screen>().Fields.Single(x => x.Column.Name=="Birthdate"),screenFromSheet));
			_kit.Api.Documents["/screens/93"]=MakeAnswer(screenFromSheet);
			screenFromSheet.Age=9;
			B.Screens.Update(screenFromSheet);
			FormsKit.AssertJson("{'Age':9}",_kit.GetBody());
			screenFromSheet.Age=8;
			screenFromSheet.Birthdate=new DateTime(2018,6,7);
			B.Screens.Update(screenFromSheet);
			FormsKit.AssertJson("{'Birthdate':'2018-06-07'}",_kit.GetBody());
		}
		#endregion Screenings

		#region The whole area
		[TestMethod]
		public void MaintenanceChecks_FixThroughTheApi_ARefusalIsALineOfTheLog() {
			_kit.Api.Serve(ApiOperations.RunImagesMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Log"]="Fixed: 2\r\n",["Mode"]="Fix",["NumberFound"]=2 });
			Func<bool,B.DbmMode,string>[] arrayChecks=new Func<bool,B.DbmMode,string>[] { B.DatabaseMaintenances.DocumentWithInvalidDate,B.DatabaseMaintenances.DocumentWithNoCategory,
				B.DatabaseMaintenances.SheetDepositSlips,B.DatabaseMaintenances.SheetFieldsWithEmptyItemColor,B.DatabaseMaintenances.SheetsWithNoSheetFields };
			foreach(Func<bool,B.DbmMode,string> funcCheck in arrayChecks) {
				Assert.AreEqual("Fixed: 2\r\n",funcCheck(false,B.DbmMode.Fix));
				Assert.AreEqual(funcCheck.Method.Name,(string?)_kit.GetBody()["Check"]);
			}
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"no_image_category","There is no image category.");
			StringAssert.StartsWith(B.DatabaseMaintenances.DocumentWithNoCategory(true,B.DbmMode.Fix),"DocumentWithNoCategory: not fixed:");
		}

		///<summary>Every public writer of the forms' tables is routed or stops: a method of these classes that runs a write without asking first is a new way past the API. The one
		///exception is listed in docs/port-notes/MA-ROUTE-FORMS.md.</summary>
		[TestMethod]
		public void EveryWriterOfTheFormsTables_AsksWhetherTheAreaIsRouted() {
			string folder=Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDentalBusiness","Data Interface");
			int countWriters=0;
			List<string> listNotAsking=new List<string>();
			foreach(string name in new[] { "Sheets","SheetFields","SheetDefs","SheetFieldDefs","EForms","EFormFields","EFormDefs","EFormFieldDefs","EobAttaches","Screens","ScreenGroups",
				"ScreenPats" })
			{
				string text=Regex.Replace(File.ReadAllText(Path.Combine(folder,name+".cs")).Replace("\r\n","\n"),@"/\*.*?\*/","",RegexOptions.Singleline);
				foreach(string method in Regex.Split(text,@"\n(?=\t\t(?:public|private|internal) static )").Skip(1)) {
					if(method.TrimStart().StartsWith("private",StringComparison.Ordinal)
						|| !Regex.IsMatch(method,@"Crud\.\w+Crud\.(Insert|InsertMany|Update|Delete|DeleteMany|Sync)\(|Db\.NonQ"))
					{
						continue;
					}
					countWriters++;
					if(!Regex.IsMatch(method,@"ImagesCalls\.(IsRouted|IsOn|CheckDirect)\(")) {
						listNotAsking.Add(name+": "+Regex.Match(method,@"(\w+)\(").Groups[1].Value);
					}
				}
			}
			Assert.AreEqual("EobAttaches: DeleteOfCancelledPayment",string.Join(", ",listNotAsking));
			Assert.IsTrue(countWriters>30,countWriters.ToString());
		}

		[TestMethod]
		public void TheAreaIsOffInThisBuild_AndNamesItsOperationsOnce() {
			Assert.IsFalse(ApiRouting.AreasInThisBuild.Contains(ApiArea.Images));
			CollectionAssert.AllItemsAreUnique(ImagesOperations.OperationIds.ToList());
			ApiRouting.FuncIsRoutedOverride=null;
			Assert.IsFalse(ImagesCalls.IsOn());
			Assert.IsFalse(ImagesCalls.IsRouted());
			ImagesCalls.CheckDirect("A test");
		}
		#endregion The whole area
	}
}
