// READS-G6 (docs/specs/api-reads.md, sections 4.3, 11 and 15.1): the switch for reading through the OpenPMS API. No area is on in this build, off it asks nothing, and one cannot be put
// on while a table that its screens show is still written directly.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReadAreaTests {
		private const string ADDRESS="api.example.com:8443";
		private static readonly string[] _arrayOperationsMade=new[] { "getMaintItem","listMaintItems" };
		///<summary>The names of docs/specs/api-reads.tsv for the areas.</summary>
		private static readonly Dictionary<string,ApiArea[]> _dictionaryAreas=new Dictionary<string,ApiArea[]> {
			["Accounting, time clock and supplies"]=new[] { ApiArea.Accounting,ApiArea.TimeClock,ApiArea.Supplies },
			["Appointments and schedule"]=new[] { ApiArea.Appointments },
			["Chart and clinical"]=new[] { ApiArea.Clinical },
			["Claims"]=new[] { ApiArea.Claims },
			["E-mail"]=new[] { ApiArea.Email,ApiArea.CommOptOut },
			["Images, sheets and forms"]=new[] { ApiArea.Images },
			["Insurance setup and fees"]=new[] { ApiArea.InsuranceSetup },
			["Ledger"]=new[] { ApiArea.Ledger },
			["Maintenance"]=new[] { ApiArea.Maintenance },
			["Patients and family"]=new[] { ApiArea.Patients,ApiArea.PatientMerge },
			["Procedures"]=new[] { ApiArea.Procedures },
			["Recalls"]=new[] { ApiArea.Recalls },
			["Security and practice"]=new[] { ApiArea.Security,ApiArea.Preferences },
			["Setup lists"]=new[] { ApiArea.SetupLists },
			["Statements and aging"]=new[] { ApiArea.Statements },
			["Tasks, commlog and alerts"]=new[] { ApiArea.TasksCommlog },
			["Treatment plans"]=new[] { ApiArea.TreatmentPlans },
		};
		///<summary>The tracks of tests/ProjectFileTests/DirectWriters.tsv. "routed" and "M-L" are told by the table (GetWriter), "none" is no area's.</summary>
		private static readonly Dictionary<string,ApiArea> _dictionaryTracks=new Dictionary<string,ApiArea> {
			["M-A"]=ApiArea.SetupLists,["M-B"]=ApiArea.Procedures,["M-C"]=ApiArea.Patients,["M-D"]=ApiArea.Appointments,["M-E"]=ApiArea.TreatmentPlans,["M-F"]=ApiArea.InsuranceSetup,
			["M-G"]=ApiArea.Clinical,["M-H"]=ApiArea.Images,["M-I"]=ApiArea.TasksCommlog,["M-J"]=ApiArea.Ledger,["M-K"]=ApiArea.Security,
		};

		private static SystemCapabilities CapabilitiesWith(params string[] arrayOperationIds) {
			SystemCapabilities systemCapabilities=FakeApiServer.MakeCapabilities();
			SystemPart systemPart=new SystemPart { Name="reads",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/maintitems",Since="1.1",Operations=arrayOperationIds.ToList() });
			foreach(IGrouping<string,(string path,string feature)> grouping in ApiRouting.GetReadFeatures(ApiArea.ReferenceData).GroupBy(x => x.path)) {//ProgramLinkCredentialTests has what is without them
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=grouping.Key,Since="1.1",Features=grouping.Select(x => x.feature).ToList() });
			}
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		[TestCleanup]
		public void CleanUp() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
		}

		[TestMethod]
		public void IsReadRouted_NoAreaOfThisBuild_AndNothingIsAsked() {
			Assert.AreEqual(0,ApiRouting.AreasReadInThisBuild.Count,"Every area lands switched off; the one release puts them all in (docs/specs/api-reads.md, section 11).");
			int countAsked=0;
			//Even with the API down and no address: an area that is off is read from the database, as today.
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			apiFailFast.NoteFailure();
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				Assert.IsFalse(ApiRouting.IsReadRouted(apiArea),apiArea.ToString());
				Assert.IsFalse(ApiRouting.IsReadRouted(apiArea,ApiRouting.AreasReadInThisBuild,false,() => { countAsked++; return null; },apiFailFast,"",x => { countAsked++; return new[] { "a" }; }),
					apiArea.ToString());
			}
			Assert.AreEqual(0,countAsked);
		}

		[TestMethod]
		public void IsReadRouted_IsASwitchOfItsOwn() {
			ApiRouting.FuncIsRoutedOverride=x => true;
			Assert.IsFalse(ApiRouting.IsReadRouted(ApiArea.Maintenance),"Saved through the API, read from the database: as today.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			Assert.IsTrue(ApiRouting.IsReadRouted(ApiArea.Patients));
			Assert.IsFalse(ApiRouting.IsReadRouted(ApiArea.Ledger));
			Assert.IsFalse(ApiRouting.IsRouted(ApiArea.Patients),"A test that reads through the API does not save through it for that.");
		}

		[TestMethod]
		public void IsReadInThisBuild_IsTheSwitchAlone() {
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				Assert.AreEqual(ApiRouting.AreasReadInThisBuild.Contains(apiArea),ApiRouting.IsReadInThisBuild(apiArea),apiArea.ToString());
			}
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
			Assert.IsTrue(ApiRouting.IsReadInThisBuild(ApiArea.Appointments));
			Assert.IsFalse(ApiRouting.IsReadInThisBuild(ApiArea.Patients));
		}

		[TestMethod]
		public void IsReadRouted_SwitchedOn_Served_True_ElseUnavailable_NeverTheDatabase() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			ApiArea[] arrayAreas=new[] { ApiArea.Maintenance };
			bool IsOn(ApiArea apiArea,bool hasAddress,Func<SystemCapabilities?> func,Func<ApiArea,IReadOnlyList<string>>? funcOperations) {
				return ApiRouting.IsReadRouted(apiArea,arrayAreas,hasAddress,func,apiFailFast,ADDRESS,funcOperations);
			}
			void AssertUnavailable(string code,bool hasAddress,Func<SystemCapabilities?> func,Func<ApiArea,IReadOnlyList<string>>? funcOperations,string message) {
				Assert.AreEqual(code,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => IsOn(ApiArea.Maintenance,hasAddress,func,funcOperations),message).Code,message);
			}
			SystemCapabilities Served() => CapabilitiesWith(_arrayOperationsMade);
			Assert.IsTrue(IsOn(ApiArea.Maintenance,true,Served,x => _arrayOperationsMade));
			Assert.IsFalse(IsOn(ApiArea.Ledger,true,Served,x => _arrayOperationsMade),"Another area stays off.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NOT_SERVED,true,() => CapabilitiesWith(_arrayOperationsMade[0]),x => _arrayOperationsMade,"One operation is not served.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NOT_SERVED,true,Served,null,"No operations are named yet: it cannot be switched on by the list alone.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NOT_SERVED,true,() => null,x => _arrayOperationsMade,"Capabilities that could not be read.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NO_ADDRESS,false,Served,x => _arrayOperationsMade,"No address on this computer.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NOT_ANSWERING,true,() => throw new ApiException("createAuthSession",0,"","","No connection could be made."),
				x => _arrayOperationsMade,"The API is down.");
			AssertUnavailable(ApiAreaUnavailableException.CODE_NOT_ANSWERING,true,Served,x => _arrayOperationsMade,"And stays so, without waiting, until an answer comes.");
			apiFailFast.NoteSuccess();
			Assert.IsTrue(IsOn(ApiArea.Maintenance,true,Served,x => _arrayOperationsMade));
		}

		///<summary>A locked user gets no session, and that is the API's answer: staff read it, and until when, and not that the API does not answer. Nothing else on this computer fails for it.</summary>
		[TestMethod]
		public void ALockedUser_ReadsThat_AndTheApiCountsAsAnswering() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			ApiUserLockedException apiUserLockedException=new ApiUserLockedException(new DateTimeOffset(2026,3,4,10,45,0,TimeSpan.Zero));
			SystemCapabilities? Locked() => throw apiUserLockedException;
			void AssertSaid(Action action) {
				ApiAreaUnavailableException apiAreaUnavailableException=Assert.ThrowsExactly<ApiAreaUnavailableException>(action);
				Assert.AreEqual(apiUserLockedException.Message,apiAreaUnavailableException.Message);
				Assert.AreEqual(apiUserLockedException.Message,apiAreaUnavailableException.GetNoAnswerText("Not answering."));
				Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,apiAreaUnavailableException.Code,"What waits goes on waiting.");
				Assert.IsFalse(apiFailFast.IsFailing());
			}
			AssertSaid(() => ApiRouting.IsReadRouted(ApiArea.Maintenance,new[] { ApiArea.Maintenance },true,Locked,apiFailFast,ADDRESS,x => _arrayOperationsMade));
			AssertSaid(() => ApiClaims.CheckServedForProgramSends(true,Locked,apiFailFast,ADDRESS));
			Assert.IsTrue(ApiRouting.IsReadRouted(ApiArea.Maintenance,new[] { ApiArea.Maintenance },true,() => CapabilitiesWith(_arrayOperationsMade),apiFailFast,ADDRESS,x => _arrayOperationsMade),
				"At once when the time is over.");
		}

		///<summary>READS-L5: IsReadRouted opens the session and waits for the API when the area is on, so a reading method asks it, inside the function that its screen gives ScreenLoader. A window
		///asks IsReadInThisBuild, which waits for nothing.</summary>
		[TestMethod]
		public void NoWindow_AsksWhatWaitsForTheApi() {
			string root=ApiAreaTests.FindRepoRoot();
			string[] arrayFiles=new[] { "OpenPmsDental","WpfControlsOD" }
				.SelectMany(x => Directory.EnumerateFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar) && File.ReadAllText(x).Contains("IsReadRouted("))
				.Select(x => Path.GetFileName(x)).ToArray();
			Assert.AreEqual(0,arrayFiles.Length,string.Join(", ",arrayFiles));
		}

		///<summary>READS-L5: what is read follows the event stream, so a server without it serves no area for reading.</summary>
		[TestMethod]
		public void ReadOperations_HaveTheEventStream() {
			foreach(ApiArea apiArea in Enum.GetValues<ApiArea>()) {
				IReadOnlyList<string> listOperationIds=ApiRouting.GetReadOperationIds(apiArea);
				Assert.IsTrue(listOperationIds.Count==0 || listOperationIds.Contains("streamEvents"),apiArea.ToString());
			}
			//The lists, their events and the program's status, and the calls that the server makes because the lists have no credentials of the program links (READS-L1).
			string[] arrayOfLists=ApiRouting.GetReadOperationIds(ApiArea.ReferenceData).ToArray();
			CollectionAssert.IsSubsetOf(new[] { "getReferenceData","streamEvents","getProgramStatus","showProgramLinkCredentials","requestPdmpReport","orderPostcards" },arrayOfLists);
			CollectionAssert.AllItemsAreUnique(arrayOfLists);
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			bool IsOn(params string[] arrayServed) => ApiRouting.IsReadRouted(ApiArea.ReferenceData,new[] { ApiArea.ReferenceData },true,() => CapabilitiesWith(arrayServed),apiFailFast,ADDRESS);
			Assert.IsTrue(IsOn(arrayOfLists));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => IsOn("getReferenceData","streamEvents","getProgramStatus")).Code);
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_SERVED,Assert.ThrowsExactly<ApiAreaUnavailableException>(() => IsOn("getReferenceData")).Code);
		}

		///<summary>READS-APPT, part 6: the operations that the code of Appointments' windows asks for are those that a server must have, no more and no fewer; what its saves read is in the list of the saves.</summary>
		[TestMethod]
		public void ReadOperations_OfAppointments_AreThoseOfTheCode() {
			string root=ApiAreaTests.FindRepoRoot();
			string[] arrayOfSaves=new[] { "AppointmentCalls.cs","AppointmentEditSave.cs","AppointmentMaintenance.cs","AppointmentProcedures.cs","AppointmentSaves.cs","AppointmentSetupSaves.cs","LabSaves.cs","ScheduleSaves.cs" };
			string[] arrayFiles=Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Api","Appointments"),"*.cs").Where(x => Path.GetFileName(x)!="AppointmentOperations.cs").ToArray();
			//A window's files: FormApptEdit.cs, FormApptEdit.Reads.cs and so on. One that has the area's way through the API is taken with all of them.
			string[] arrayWindows=Directory.EnumerateFiles(Path.Combine(root,"OpenPmsDental"),"*.cs",SearchOption.AllDirectories)
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar)).GroupBy(x => Path.GetFileName(x).Split('.')[0])
				.Where(x => x.Select(File.ReadAllText).Any(y => y.Contains("IsReadInThisBuild(ApiArea.Appointments") || y.Contains("ApiListWindow.IsReadThroughApi"))).SelectMany(x => x).ToArray();
			Assert.IsTrue(arrayWindows.Length>=10,"The windows are looked for by words that the code does not have any more: "+string.Join(", ",arrayWindows.Select(Path.GetFileName)));
			//The setup lists: what a method of the business classes returns when the area is read through the API
			List<string> listRouted=Directory.GetFiles(Path.Combine(root,"OpenPmsDentalBusiness","Data Interface"),"*.cs").SelectMany(x => Regex.Matches(File.ReadAllText(x),
				@"(?m)^(\t*)if\([^\n]*IsReadRouted\((?:Api\.)?ApiArea\.Appointments\)[^\n]*\{[^\n]*\n((?:.|\n)*?)^\1\}").Select(y => y.Groups[2].Value)).ToList();
			Assert.IsTrue(listRouted.Count>=10,"The methods are looked for by words that the code does not have any more: "+listRouted.Count);
			SortedSet<string> setAsked=FindReadOperations(arrayFiles.Where(x => !arrayOfSaves.Contains(Path.GetFileName(x))).Concat(arrayWindows).Select(File.ReadAllText).Concat(listRouted));
			setAsked.Remove(ApiOperations.GetHealth.OperationId);//the copy of the schedule asks whether the server is there
			string[] arrayListed=ApiRouting.GetReadOperationIds(ApiArea.Appointments).Except(new[] { ApiEventStream.OperationId,ApiOperations.GetProgramStatus.OperationId }).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			CollectionAssert.AreEqual(setAsked.ToArray(),arrayListed,"Asked for: "+string.Join(" ",setAsked)+"\r\nIn ApiRouting.GetReadOperationIds: "+string.Join(" ",arrayListed));
			SortedSet<string> setOfSaves=FindReadOperations(arrayFiles.Where(x => arrayOfSaves.Contains(Path.GetFileName(x))).Select(File.ReadAllText));
			Assert.AreEqual("",string.Join(" ",setOfSaves.Except(OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentOperations.OperationIds)),"Read by a save, and not in AppointmentOperations.OperationIds.");
		}

		///<summary>The GET operations that the texts name, and the rows that they ask for by their table or with a filter.</summary>
		private static SortedSet<string> FindReadOperations(IEnumerable<string> enumerableTexts) {
			SortedSet<string> setFound=new SortedSet<string>(StringComparer.Ordinal);
			foreach(string text in enumerableTexts) {
				foreach(Match match in Regex.Matches(text,@"\bApiOperations\.(\w+)")) {
					if(typeof(ApiOperations).GetField(match.Groups[1].Value)?.GetValue(null) is ApiOperation apiOperation && (apiOperation.Method=="GET" || apiOperation.IsReadsOnly)) {
						setFound.Add(apiOperation.OperationId);
					}
				}
				foreach(Match match in Regex.Matches(text,@"\bApiRows\.(Get|List)<(\w+)>")) {
					Type typeRow=typeof(ApiRows).Assembly.GetType("OpenPmsDentalBusiness."+match.Groups[2].Value,throwOnError:true)!;
					setFound.Add((match.Groups[1].Value=="Get" ? ApiRowTables.Get(typeRow).Get! : ApiRowTables.Get(typeRow).List!).OperationId);
				}
				foreach(Match match in Regex.Matches(text,@"\bnew (?:Api\.Rows\.)?(\w+Filter)\b")) {
					Type? type=typeof(ApiRows).Assembly.GetType(typeof(ApiRows).Namespace+"."+match.Groups[1].Value);
					if(type?.BaseType!=null && type.BaseType.IsGenericType && type.BaseType.GetGenericTypeDefinition()==typeof(ApiRowFilter<>)) {
						setFound.Add(ApiRowTables.Get(type.BaseType.GetGenericArguments()[0]).List!.OperationId);
					}
				}
			}
			return setFound;
		}

		[TestMethod]
		public void AreasRead_NoTableTheirScreensShowIsWrittenDirectly() {
			Assert.AreEqual("",string.Join("\r\n",FindDirectWriters(ApiRouting.AreasReadOfRelease,ApiRouting.AreasOfRelease.Append(ApiArea.Claims).ToArray())),//the claims' owner is a setting: ReleaseCombinations.GetProblemOfClaims
				"docs/specs/api-reads.md, section 4.3: a computer that still writes such a table directly sends no event, and the screen stays old. Switch these areas' saves on first.");
		}

		[TestMethod]
		public void FindDirectWriters_NamesTheAreasThatAreMissing() {
			Assert.AreEqual("",string.Join("\r\n",FindDirectWriters(new[] { ApiArea.Maintenance },ApiRouting.AreasInThisBuild)),"Its own windows show its own tables, and it is saved through the API.");
			List<string> listPatients=FindDirectWriters(new[] { ApiArea.Patients },ApiRouting.AreasInThisBuild);
			CollectionAssert.Contains(listPatients,"Patients shows patient, which Patients still writes directly");
			CollectionAssert.Contains(listPatients,"Patients shows insplan, which InsuranceSetup still writes directly");
			Assert.IsFalse(listPatients.Any(x => x.Contains("shows recall,")),"Recalls are the API's.");
			List<string> listLists=FindDirectWriters(new[] { ApiArea.ReferenceData },ApiRouting.AreasInThisBuild);
			CollectionAssert.Contains(listLists,"ReferenceData shows definition, which SetupLists still writes directly");
			CollectionAssert.Contains(listLists,"ReferenceData shows provider, which Security still writes directly");
			//With every area's saves on nothing is left, but the claims, whose area has a setting (Legacy Open Dental claims) and never is in AreasInThisBuild.
			ApiArea[] arrayAll=Enum.GetValues<ApiArea>().Where(x => x!=ApiArea.Claims).ToArray();
			List<string> listAll=FindDirectWriters(arrayAll,arrayAll);
			Assert.IsTrue(listAll.Count>0 && listAll.All(x => x.EndsWith("which Claims still writes directly",StringComparison.Ordinal)),string.Join("\r\n",listAll));
			Assert.AreEqual(0,FindDirectWriters(arrayAll,Enum.GetValues<ApiArea>()).Count);
		}

		///<summary>Each table that a window of listAreasRead shows and that an area outside listAreasWritten writes: from the inventory of reads and the list of direct writers.</summary>
		private static List<string> FindDirectWriters(IReadOnlyCollection<ApiArea> listAreasRead,IReadOnlyCollection<ApiArea> listAreasWritten) {
			string root=ApiAreaTests.FindRepoRoot();
			Dictionary<string,ApiArea> dictionaryWriters=new Dictionary<string,ApiArea>(StringComparer.Ordinal);
			foreach(string[] arrayRow in File.ReadAllLines(Path.Combine(root,"tests","ProjectFileTests","DirectWriters.tsv")).Where(x => x!="" && x[0]!='#').Select(x => x.Split('\t'))) {
				if(arrayRow[0]!="none") {
					dictionaryWriters.Add(arrayRow[1],GetWriter(arrayRow[0],arrayRow[1]));
				}
			}
			string[][] arrayReads=File.ReadAllLines(Path.Combine(root,"docs","specs","api-reads.tsv")).Select(x => x.Split('\t')).ToArray();
			int Column(string name) => Array.IndexOf(arrayReads[0],name);
			int shipped=Column("shipped");
			int kind=Column("kind");
			int use=Column("use");
			int area=Column("area");
			int tables=Column("tables");
			SortedSet<string> setFound=new SortedSet<string>(StringComparer.Ordinal);
			foreach(string[] arrayRow in arrayReads.Skip(1)) {
				//Not what a window shows: tools, the schema's steps and Database Maintenance, what only a save reads, and what nothing calls.
				if(arrayRow[shipped]!="yes" || arrayRow[use]=="part of a save" || arrayRow[use]=="no caller"
					|| new[] { "schema","maintenance","connection and tools","SQL a user wrote" }.Contains(arrayRow[kind]) || arrayRow[area]=="Other" || arrayRow[area]=="Removed features")
				{
					continue;
				}
				Assert.IsTrue(_dictionaryAreas.ContainsKey(arrayRow[area]),"api-reads.tsv has an area that this test does not know: "+arrayRow[area]);
				//A list in memory is read with all others (RD-1), whichever area saves it.
				foreach(ApiArea apiArea in (arrayRow[kind]=="cache" ? new[] { ApiArea.ReferenceData } : _dictionaryAreas[arrayRow[area]]).Where(x => listAreasRead.Contains(x))) {
					foreach(string table in arrayRow[tables].Split(' ',StringSplitOptions.RemoveEmptyEntries)) {
						if(dictionaryWriters.TryGetValue(table,out ApiArea apiAreaWriter) && !listAreasWritten.Contains(apiAreaWriter)) {
							setFound.Add(apiArea+" shows "+table+", which "+apiAreaWriter+" still writes directly");
						}
					}
				}
			}
			return setFound.ToList();
		}

		private static ApiArea GetWriter(string track,string table) {
			if(table=="preference") {
				return ApiArea.Preferences;
			}
			if(track=="M-L") {
				return table.StartsWith("suppl",StringComparison.Ordinal) ? ApiArea.Supplies
					: new[] { "clockevent","timeadjust","payperiod","timecardrule","employee" }.Contains(table) ? ApiArea.TimeClock : ApiArea.Accounting;
			}
			if(track!="routed") {
				Assert.IsTrue(_dictionaryTracks.ContainsKey(track),"DirectWriters.tsv has a track that this test does not know: "+track);
				return _dictionaryTracks[track];
			}
			foreach((string start,ApiArea apiArea) in new[] { ("email",ApiArea.Email),("commoptout",ApiArea.CommOptOut),("recall",ApiArea.Recalls),("maint",ApiArea.Maintenance),
				("statement",ApiArea.Statements),("stmt",ApiArea.Statements),("dunning",ApiArea.Statements),("ebill",ApiArea.Statements),("famaging",ApiArea.Statements),
				("claim",ApiArea.Claims),("etrans",ApiArea.Claims) })
			{
				if(table.StartsWith(start,StringComparison.Ordinal)) {
					return apiArea;
				}
			}
			Assert.Fail("DirectWriters.tsv: which area writes "+table+"? Add it here.");
			return default;
		}
	}
}
