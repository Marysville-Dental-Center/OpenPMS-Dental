// API-CLOCK (docs/port-notes/API-CLOCK.md): the program's wall clock and the API's moments, on a computer that is in another time zone than the practice: what is sent for both changes of the clocks in a
// year, that a time comes back as it went, what is done when the practice's zone is not known, and that no other place of the program makes an offset. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PracticeClockTests {
		private static readonly TimeZoneInfo _pacific=ApiPracticeTime.FromName("America/Los_Angeles").TimeZone;
		///<summary>Never this computer's: three hours or more away.</summary>
		private static readonly TimeZoneInfo _elsewhere=ApiPracticeTime.FromName(TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026,1,15))==TimeSpan.FromHours(-5) ? "America/Los_Angeles" : "America/New_York").TimeZone;

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		private static void SetZone(TimeZoneInfo? timeZoneInfo) {
			PracticeClock.FuncGetPracticeTimeOverride=() => timeZoneInfo==null ? null : new ApiPracticeTime(timeZoneInfo,true);
		}

		#region What is sent
		///<summary>By the rule of the day of the value, not of today. The skipped hour is the time one hour later; the hour that comes twice is the first of the two.</summary>
		[TestMethod]
		[DataRow("2026-03-08 01:59:59","2026-03-08T01:59:59-08:00","2026-03-08 01:59:59")]
		[DataRow("2026-03-08 02:30:00","2026-03-08T02:30:00-08:00","2026-03-08 03:30:00")]
		[DataRow("2026-03-08 03:00:00","2026-03-08T03:00:00-07:00","2026-03-08 03:00:00")]
		[DataRow("2026-11-01 00:59:59","2026-11-01T00:59:59-07:00","2026-11-01 00:59:59")]
		[DataRow("2026-11-01 01:30:00","2026-11-01T01:30:00-07:00","2026-11-01 01:30:00")]
		[DataRow("2026-11-01 02:00:00","2026-11-01T02:00:00-08:00","2026-11-01 02:00:00")]
		[DataRow("2026-01-15 09:00:00","2026-01-15T09:00:00-08:00","2026-01-15 09:00:00")]
		[DataRow("2026-07-15 09:00:00","2026-07-15T09:00:00-07:00","2026-07-15 09:00:00")]
		public void ATime_IsSentWithThePracticesOffsetOfItsDay_AndComesBack(string wall,string sent,string back) {
			SetZone(_pacific);
			DateTime dateTime=DateTime.ParseExact(wall,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
			Assert.AreEqual(sent,PracticeClock.ToApiText(dateTime));
			Assert.AreEqual(sent,PracticeClock.ToApiText(DateTime.SpecifyKind(dateTime,DateTimeKind.Local)),"the kind says nothing: a window's time is the practice's");
			DateTimeOffset dateTimeOffset=DateTimeOffset.Parse(sent,CultureInfo.InvariantCulture);
			Assert.AreEqual(back,PracticeClock.FromApi(dateTimeOffset).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
			Assert.AreEqual(back,PracticeClock.FromApi(dateTimeOffset.ToUniversalTime()).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),"one of the API's own times, in UTC");
		}

		[TestMethod]
		public void NoDate_IsNone() {
			SetZone(null);
			Assert.IsNull(PracticeClock.ToApi(DateTime.MinValue));
			Assert.IsNull(PracticeClock.ToApiText(DateTime.MinValue));
			Assert.IsNull(PracticeClock.ToApiOrByThisComputer(DateTime.MinValue));
			Assert.AreEqual(DateTime.MinValue,PracticeClock.FromApi(null));
		}

		private static DateTimeOffset Moment(DateTime dateTime,TimeZoneInfo timeZoneInfo) {
			return new DateTimeOffset(dateTime,timeZoneInfo.GetUtcOffset(dateTime));
		}

		///<summary>The rows of every table that is saved through the API, and the times that areas put in requests of their own.</summary>
		[TestMethod]
		public void OnAComputerInAnotherZone_ARowsTime_IsThePractices_AndComesBack() {
			SetZone(_elsewhere);
			DateTime dateTime=new DateTime(2026,7,1,9,30,15);
			ApiRowTable apiRowTable=ApiRowTables.Get<B.TimeAdjust>();
			JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,new B.TimeAdjust { EmployeeNum=3,TimeEntry=dateTime,Note="" });
			Assert.AreEqual(Moment(dateTime,_elsewhere),DateTimeOffset.Parse((string)jsonObject["TimeEntry"]!,CultureInfo.InvariantCulture));
			Assert.AreEqual(_elsewhere.GetUtcOffset(dateTime),DateTimeOffset.Parse((string)jsonObject["TimeEntry"]!,CultureInfo.InvariantCulture).Offset);
			Assert.AreEqual(dateTime,(DateTime)ApiRowValues.FromAnswer(apiRowTable.Fields.Single(x => x.Column.Name=="TimeEntry"),jsonObject,"getTimeAdjust")!);
			Assert.AreEqual((string?)jsonObject["TimeEntry"],(string?)AppointmentCalls.ToDateTime(dateTime));
			Assert.AreEqual((string?)jsonObject["TimeEntry"],PracticeClock.ToApiText(dateTime));
		}

		///<summary>Released: an e-mail made or changed on such a computer was stored hours off, and Remove Old Data deleted up to another hour.</summary>
		[TestMethod]
		public void OnAComputerInAnotherZone_AnEmailsTime_IsThePractices() {
			SetZone(_elsewhere);
			DateTime dateTime=new DateTime(2026,12,1,8,0,0);
			B.EmailMessage emailMessage=new B.EmailMessage { MsgDateTime=dateTime };
			Assert.AreEqual(Moment(dateTime,_elsewhere),ApiEmail.ToCreate(emailMessage).MsgDateTime);
			Assert.AreEqual(Moment(dateTime,_elsewhere),ApiEmail.ToUpdate(emailMessage,out _).MsgDateTime);
			emailMessage.MsgDateTime=DateTime.MinValue;
			ApiEmail.CopyRecorded(new EmailMessage { MsgDateTime=Moment(dateTime,_elsewhere).ToUniversalTime() },emailMessage);
			Assert.AreEqual(dateTime,emailMessage.MsgDateTime);
		}

		///<summary>Released: the API compares when each procedure of the claim was changed last. Hours off, it took every payment entered on such a computer for one that somebody else changed meanwhile.</summary>
		[TestMethod]
		public void OnAComputerInAnotherZone_AnInsurancePaymentsRows_AreNotTakenForChanged() {
			SetZone(_elsewhere);
			DateTime dateTime=new DateTime(2026,12,1,9,30,0);
			ClaimPaymentEntry claimPaymentEntry=B.ClaimsPaymentRouted.MakePaymentEntry(B.ClaimsPaymentRouted.ModeInPlace,new[] { new B.ClaimProc { ClaimProcNum=701 } },
				new Dictionary<long,DateTime> { { 701,dateTime } });
			Assert.AreEqual(Moment(dateTime,_elsewhere),claimPaymentEntry.Procedures.Single().SecDateTEdit);
		}
		#endregion What is sent

		#region The zone is not known
		[TestMethod]
		public void WithoutTheZone_NothingIsStoredWrongly_AndWhatWorkedGoesOn() {
			SetZone(null);
			DateTime dateTime=new DateTime(2026,7,1,9,30,15);
			Assert.AreEqual(PracticeClock.TEXT_UNKNOWN,Assert.ThrowsExactly<ApiConfigurationException>(() => PracticeClock.ToApi(dateTime)).Message);
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiRowValues.ToJson(ApiRowTables.Get<B.TimeAdjust>(),new B.TimeAdjust { TimeEntry=dateTime,Note="" }));
			DateTimeOffset dateTimeOffset=Moment(dateTime,TimeZoneInfo.Local);
			Assert.AreEqual(dateTimeOffset,ApiEmail.ToCreate(new B.EmailMessage { MsgDateTime=dateTime }).MsgDateTime);
			Assert.AreEqual(dateTime,PracticeClock.FromApi(new DateTimeOffset(dateTime,TimeSpan.FromHours(3))),"with the practice's offset it is right as it is");
			Assert.AreEqual(dateTime,PracticeClock.FromApi(dateTimeOffset.ToUniversalTime()),"the API's own time");
		}

		private static void WithSignIn(string? timeZone,Action<ApiSignInSession,List<string>> action) {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.TimeZone=timeZone;
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			action(new ApiSignInSession(() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1"),TimeProvider.System,() => DateTimeOffset.MinValue,listLog.Add),listLog);
		}

		///<summary>Read once with the session, kept when it times out (a save is made ready before the next one opens), gone with the sign-in; and logged when there is none.</summary>
		[TestMethod]
		public void TheZone_ComesWithTheSession() {
			WithSignIn("America/New_York",(apiSignInSession,listLog) => {
				Assert.IsNull(apiSignInSession.GetPracticeTime());
				apiSignInSession.GetSession(null).Revoke();
				Assert.IsNull(apiSignInSession.GetCapabilities());
				Assert.AreEqual(TimeSpan.FromHours(-5),apiSignInSession.GetPracticeTime()!.TimeZone.GetUtcOffset(new DateTime(2026,1,15)));
				Assert.IsFalse(listLog.Any(x => x.Contains("time zone")),string.Join("\n",listLog));
				apiSignInSession.EndSignIn(out _);
				Assert.IsNull(apiSignInSession.GetPracticeTime());
			});
			foreach(string timeZone in new[] { "","Nowhere/Nothing" }) {
				WithSignIn(timeZone,(apiSignInSession,listLog) => {
					apiSignInSession.GetSession(null);
					Assert.IsNull(apiSignInSession.GetPracticeTime());
					Assert.AreEqual(1,listLog.Count(x => x.Contains("e-mail and claims go with this computer's")),string.Join("\n",listLog));
				});
			}
		}
		#endregion The zone is not known

		///<summary>One place makes a moment of a wall clock's time, and one gives a moment back as such a time. What is left elsewhere is a moment that the program knows as one, or a certificate's, a token's or
		///a recording's, shown in the computer's time.</summary>
		[TestMethod]
		public void NoOtherPlace_MakesAnOffset() {
			string root=ApiAreaTests.FindRepoRoot();
			Dictionary<string,string> dictKnown=new Dictionary<string,string> {
				["Api/PracticeClock.cs"]="the place itself",
				["Api/ApiConnection.cs"]="when this computer was used last: a moment",
				["Api/ApiFrontDesk.cs"]="ApiPracticeTime, which it uses",
				["Api/Clinical/PdmpCalls.cs"]="the start and the end of a certificate",
				["Api/ApiServerClock.cs"]="the database's time, kept as if it were in UTC, for the server's day alone",
				["Api/Comm/CommFormat.cs"]="the CRM's zone when the practice's is not known",
				["Api/Comm/CrmSession.cs"]="the CRM's zone until its capabilities are read",
				["Api/Email/EmailCertificateWindow.cs"]="the end of a certificate",
				["Api/SetupLists/ProgramLinkSave.cs"]="the end of a token, in UTC",
				["Api/Workflow/PredetClient.cs"]="a fixed moment",
				["Eclaims/CdaExchange.cs"]="when an answer's file was written on this computer, in UTC: a moment",
				["Eclaims/LegacyReports.cs"]="when a report file was made on this computer: a moment",
				["Eclaims/LegacySendJournal.cs"]="a file's time, in UTC",
			};
			Regex regex=new Regex(@"new DateTimeOffset\(|LocalDateTime|\.ToLocalTime\(\)|TimeZoneInfo\.Local\b|DateTimeKind\.Local|sszzz");
			List<string> listFound=new List<string>();
			foreach(string folder in new[] { "Api","Logic","Eclaims","WebBridges/Erx" }) {
				string pathFolder=Path.Combine(root,"OpenPmsDentalBusiness",folder.Replace('/',Path.DirectorySeparatorChar));
				foreach(string path in Directory.GetFiles(pathFolder,"*.cs",SearchOption.AllDirectories)) {
					string name=Path.GetRelativePath(Path.Combine(root,"OpenPmsDentalBusiness"),path).Replace('\\','/');
					if(name.StartsWith("Api/Generated/",StringComparison.Ordinal) || name.StartsWith("Api/Speech/",StringComparison.Ordinal)) {
						continue;//recordings and what is heard: moments of this computer
					}
					if(name=="Api/Comm/CommClient.cs" || name=="Api/Comm/CommContactUpdate.Partial.cs") {
						continue;//write a moment they are given
					}
					if(regex.IsMatch(File.ReadAllText(path)) && !dictKnown.ContainsKey(name)) {
						listFound.Add(name);
					}
				}
			}
			Assert.AreEqual("",string.Join(", ",listFound),"A wall clock's time goes through PracticeClock; a moment is added to the list here, with what it is.");
		}

		///<summary>A DateTime given where a DateTimeOffset is asked for becomes one with this computer's offset, and nothing in the source shows it: such conversions are found in what was built.</summary>
		[TestMethod]
		public void NoTime_BecomesAMomentUnseen() {
			foreach(Type type in new[] { typeof(PracticeClock),typeof(OpenPmsDental.FormProcTPEdit) }) {
				using FileStream fileStream=File.OpenRead(type.Assembly.Location);
				using PEReader peReader=new PEReader(fileStream);
				MetadataReader metadataReader=peReader.GetMetadataReader();
				HashSet<int> hashSetTokens=metadataReader.MemberReferences.Where(x => {
					MemberReference memberReference=metadataReader.GetMemberReference(x);
					return metadataReader.GetString(memberReference.Name)=="op_Implicit" && memberReference.Parent.Kind==HandleKind.TypeReference
						&& metadataReader.GetString(metadataReader.GetTypeReference((TypeReferenceHandle)memberReference.Parent).Name)==nameof(DateTimeOffset);
				}).Select(x => MetadataTokens.GetToken(x)).ToHashSet();
				List<string> listFound=new List<string>();
				foreach(MethodDefinitionHandle methodDefinitionHandle in metadataReader.MethodDefinitions) {
					MethodDefinition methodDefinition=metadataReader.GetMethodDefinition(methodDefinitionHandle);
					if(methodDefinition.RelativeVirtualAddress==0) {
						continue;
					}
					byte[] arrayIl=peReader.GetMethodBody(methodDefinition.RelativeVirtualAddress).GetILBytes()??Array.Empty<byte>();
					for(int i=0;i+5<=arrayIl.Length;i++) {
						if(arrayIl[i]==0x28 && hashSetTokens.Contains(BitConverter.ToInt32(arrayIl,i+1))) {//call
							listFound.Add(metadataReader.GetString(metadataReader.GetTypeDefinition(methodDefinition.GetDeclaringType()).Name)+"."+metadataReader.GetString(methodDefinition.Name));
						}
					}
				}
				Assert.AreEqual("",string.Join(", ",listFound.Distinct()),type.Assembly.GetName().Name);
			}
		}
	}
}
