// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of patients through the OpenPMS API, against the fake API's rows: one patient, many, a family; a birth date and a number that the user may not
// see; a patient who is deleted or gone; more patients than one question takes. That both ways give the same row is the trial's (tests/ApiTrialTests/Reads/PlainReads.cs).
// No database exists in this suite: a reader that asks it fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientRowsTests {
		private static readonly ApiRowTable _table=ApiRowTables.Get(typeof(Patient));
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private ApiTransport _transport=null!;
		private long _patNumGuarantor;
		private long _patNumChild;
		private long _patNumDeleted;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(new List<OpenPmsDentalBusiness.Provider>(),"Provider"));//a text that is filled in names the patient's provider: whatever a class before left
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			_patNumGuarantor=Add("Sample","Gail","1970-05-04","000001111");
			_patNumChild=Add("Sample","Cal","2015-03-02","000002222",_patNumGuarantor);
			_patNumDeleted=Add("Gone","Dee","1980-01-02","");
			_server.Rows.ChangeElsewhere(_table,_patNumDeleted,"PatStatus","Deleted");
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		private long Add(string lName,string fName,string birthdate,string ssn,long guarantor=0) {
			long patNum=_server.Rows!.Add(_table,new JsonObject { ["LName"]=lName,["FName"]=fName,["Birthdate"]=birthdate,["SSN"]=ssn,["PatStatus"]="Patient",["Address"]="100 Example Street",["ClinicNum"]=3 });
			_server.Rows.ChangeElsewhere(_table,patNum,"Guarantor",guarantor==0 ? patNum : guarantor);
			return patNum;
		}

		///<summary>As the API answers a user who may see neither.</summary>
		private void Hide() {
			_server.Rows!.ColumnsLeftOut=new HashSet<string> { nameof(Patient.Birthdate) };
			_server.Rows.ChangeElsewhere(_table,_patNumGuarantor,"SSN","xxxxx1111");
			_server.Rows.ChangeElsewhere(_table,_patNumChild,"SSN","xxxxx2222");
		}

		private List<string> TakeRequests() {
			List<string> listRequests=_server.GetRequests().Select(x => x.Method+" "+Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length))).ToList();
			_server.ClearRequests();
			return listRequests;
		}

		#region One patient
		[TestMethod]
		public void OnePatient_IsOneQuestion_AndNobodyIsNull() {
			Patient patient=Patients.GetPat(_patNumChild);
			Assert.AreEqual("Cal Sample 2015-03-02 000002222",patient.GetNameFL()+" "+patient.Birthdate.ToString("yyyy-MM-dd")+" "+patient.SSN);
			Assert.AreEqual(Patients.DateToAge(new DateTime(2015,3,2)),patient.Age);
			CollectionAssert.AreEqual(new[] { "GET /patients/"+_patNumChild },TakeRequests());
			Assert.IsNull(Patients.GetPat(999999));
			TakeRequests();
			Assert.IsNull(Patients.GetPat(0));
			Assert.AreEqual(0,Patients.GetLim(0).PatNum);
			Assert.AreEqual(0,TakeRequests().Count,"nothing is asked for nobody");
			Assert.AreEqual(0,Patients.GetLim(999999).PatNum,"a new row and no null, as from the database");
		}

		///<summary>It asked for the name as Merge Patients asks for who is merged: whoever may open Database Maintenance and not merge patients read "Not authorized for Patient Merge" there, and the box
		///stayed empty.</summary>
		[TestMethod]
		public void DatabaseMaintenanceOfOnePatient_ReadsTheNameFromThePatient() {
			ApiSendAsyncTests.RunInWindow(form => {
				using OpenPmsDental.FormDatabaseMaintenancePat formDatabaseMaintenancePat=new OpenPmsDental.FormDatabaseMaintenancePat(_patNumChild);
				TakeRequests();
				typeof(OpenPmsDental.FormDatabaseMaintenancePat).GetMethod("UpdateTextPatient",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formDatabaseMaintenancePat,null);
				Assert.AreEqual("Cal Sample",((System.Windows.Forms.Control)typeof(OpenPmsDental.FormDatabaseMaintenancePat).GetField("textPatient",BindingFlags.Instance|BindingFlags.NonPublic)!
					.GetValue(formDatabaseMaintenancePat)!).Text);
				CollectionAssert.AreEqual(new[] { "GET /patients/"+_patNumChild },TakeRequests());
				return System.Threading.Tasks.Task.CompletedTask;
			});
		}

		///<summary>So a question whether somebody still exists is one for the number: with null, the message about a deleted patient never came.</summary>
		[TestMethod]
		public void GetLim_IsNeverComparedWithNull() {
			System.Text.RegularExpressions.Regex regex=new System.Text.RegularExpressions.Regex(@"Patients\.GetLim\((?:[^()]|\([^()]*\))*\)\s*[!=]=\s*null");
			List<string> listFound=new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD" }
				.SelectMany(x => System.IO.Directory.GetFiles(System.IO.Path.Combine(ApiAreaTests.FindRepoRoot(),x),"*.cs",System.IO.SearchOption.AllDirectories))
				.Where(x => regex.IsMatch(System.IO.File.ReadAllText(x))).Select(x => System.IO.Path.GetFileName(x)).ToList();
			Assert.AreEqual("",string.Join(", ",listFound));
		}

		///<summary>GetLim has eleven columns, Family.GetLim nine and GetLimForPats nine or ten, as from the database: whoever counts on another being empty is not surprised.</summary>
		[TestMethod]
		public void AFewColumns_AreTheSameFewAsFromTheDatabase() {
			Patient patient=Patients.GetLim(_patNumChild);
			Assert.AreEqual("000002222 2015 3 "+_patNumGuarantor,patient.SSN+" "+patient.Birthdate.Year+" "+patient.ClinicNum+" "+patient.Guarantor);
			Assert.IsNull(patient.Address);
			Patient patientFamily=Family.GetLim(_patNumChild);
			Assert.AreEqual("000002222 1 0",patientFamily.SSN+" "+patientFamily.Birthdate.Year+" "+patientFamily.ClinicNum);
			Assert.AreEqual(0,Patients.GetLimForPats(new List<long> { _patNumChild })[0].ClinicNum);
			Assert.AreEqual(3,Patients.GetLimForPats(new List<long> { _patNumChild },doIncludeClinicNum:true)[0].ClinicNum);
			Assert.AreEqual("Sample, Cal",Patients.GetNameLF(_patNumChild).Trim());
		}

		[TestMethod]
		public void TheGuarantorOfAPatient_IsReadByTheirNumbers() {
			Assert.AreEqual(_patNumGuarantor,Patients.GetGuarForPat(_patNumChild).PatNum);
			Assert.AreEqual(2,TakeRequests().Count);
			Assert.AreEqual(_patNumGuarantor,Patients.GetGuarForPat(_patNumGuarantor).PatNum);
			Assert.AreEqual(1,TakeRequests().Count,"their own guarantor is there already");
			Assert.IsNull(Patients.GetGuarForPat(999999));
			TakeRequests();
			Assert.IsNull(Patients.GetGuarForPat(0));
			Assert.AreEqual(0,TakeRequests().Count);
		}

		///<summary>Billing, after Send: the patients whose statements did not go, in one question, however many statements each has.</summary>
		[TestMethod]
		public void TheNamesOfSkippedStatements_AreReadAtOnce() {
			WorkflowStatementRun workflowStatementRun=new WorkflowStatementRun { Skipped=new[] { _patNumChild,_patNumGuarantor,_patNumChild }.Select(x => new WorkflowStatementRunSkippedItem { PatNum=x,Reason="NoAddress" }).ToList() };
			Dictionary<long,string> dictNames=OpenPmsDental.StatementRunL.GetNamesSkipped(workflowStatementRun);
			Assert.AreEqual(1,TakeRequests().Count);
			Assert.AreEqual(2,dictNames.Count);
			Assert.AreEqual("Sample, Cal",dictNames[_patNumChild].Trim());
		}

		///<summary>For the aging of the families of a payment's patients: each guarantor once.</summary>
		[TestMethod]
		public void Guarantors_EachOnce() {
			CollectionAssert.AreEqual(new[] { _patNumGuarantor },Patients.GetGuarantorsForPatNums(new List<long> { _patNumChild,_patNumGuarantor,_patNumChild }));
			Assert.AreEqual(1,_server.GetRequests().Count);
			Assert.AreEqual(0,Patients.GetGuarantorsForPatNums(new List<long>()).Count);
		}
		#endregion One patient

		#region What the user may not see
		///<summary>Not empty, not 1/1/0001 and no age of 0: an error with the column's name, and the mask on the screen. The same for every reader, and for a copy of the row.</summary>
		[TestMethod]
		public void WhatIsHidden_IsNotKnown_AndNeverEmpty() {
			Hide();
			foreach(Patient patient in new[] { Patients.GetPat(_patNumChild),Patients.GetLim(_patNumChild),Patients.GetPat(_patNumChild).Copy(),Patients.GetMultPats(new List<long> { _patNumChild })[0] }) {
				Assert.IsFalse(patient.IsBirthdateTold);
				StringAssert.Contains(Assert.ThrowsExactly<ColumnNotKnownException>(() => patient.Birthdate).Message,"Patient.Birthdate");
				Assert.ThrowsExactly<ColumnNotKnownException>(() => patient.Age);
				StringAssert.Contains(Assert.ThrowsExactly<ColumnNotKnownException>(() => patient.SSN).Message,"Patient.SSN");
				Assert.AreEqual("xxxxx2222",patient.SsnShown);
				Assert.AreEqual("Cal",patient.FName);
				Assert.AreEqual(Patients.GetBirthdateMask(),Patients.GetBirthdateShown(patient));
				//Paper has the whole date. An answer without it is refused, never printed with a mask.
				Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => Patients.GetBirthdateForPrint(patient)).Code);
			}
		}

		///<summary>What goes onto paper is asked for as that, and only for a user from whom something is hidden: whatever else is read stays as it is.</summary>
		[TestMethod]
		public void Paper_HasThemWhole_AskedForAsAPrint() {
			JsonObject jsonObjectWhole=_server.Rows!.Get(_table,_patNumChild)!.DeepClone().AsObject();
			_server.Rows.DictForPrint[_patNumChild]=jsonObjectWhole;
			Patient patient=Patients.GetPat(_patNumChild);
			TakeRequests();
			Assert.AreEqual(new DateTime(2015,3,2).ToShortDateString(),Patients.GetBirthdateForPrint(patient));
			Assert.AreEqual(0,TakeRequests().Count,"nothing is hidden from this user");
			Hide();
			patient=Patients.GetPat(_patNumChild);
			TakeRequests();
			Assert.AreEqual(new DateTime(2015,3,2).ToShortDateString(),Patients.GetBirthdateForPrint(patient));
			Assert.AreEqual("000002222",PatientRows.WithHiddenValues(patient,HiddenValuesFor.Paper)!.SSN);
			Assert.AreEqual("GET /patients/"+_patNumChild+"?ForPrint=true",TakeRequests().Distinct().Single());
			Assert.IsFalse(patient.IsBirthdateTold,"the row itself is as it was");
			StringAssert.Contains(Assert.Throws<Exception>(() => PatientRows.WithHiddenValues(patient,HiddenValuesFor.Claim)).Message,"Unknown database","a claim is no print");
		}

		///<summary>What is made for others asks for its purpose. A refusal is one: nothing is asked of the database.</summary>
		[TestMethod]
		public void AHealthRecord_AsksForItsPurpose() {
			Hide();
			Patient patient=Patients.GetPat(_patNumChild);
			TakeRequests();
			int status=200;
			JsonObject jsonObject=new JsonObject { ["PatNum"]=_patNumChild,["SSN"]="000002222",["Birthdate"]="2015-03-02",["LeftOut"]=new JsonArray(),["Properties"]=new JsonArray() };
			_server.FuncRaw=x => !x.PathAndQuery.EndsWith("/ForProgramLink",StringComparison.Ordinal) ? null : new FakeRawAnswer { Status=status,
				ContentType=status==200 ? "application/json" : "application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes((status==200 ? jsonObject
					: new JsonObject { ["type"]="about:blank",["title"]="Refused",["status"]=status,["code"]="validation_failed" }).ToJsonString()) };
			foreach(HiddenValuesFor hiddenValuesFor in new[] { HiddenValuesFor.SummaryOfCare,HiddenValuesFor.Immunizations,HiddenValuesFor.Visits }) {
				Patient patientWhole=PatientRows.WithHiddenValues(patient,hiddenValuesFor)!;
				Assert.AreEqual("2015 000002222",patientWhole.Birthdate.Year+" "+patientWhole.SSN);
				StringAssert.Contains(_server.GetRequests().Last().Body,"\"HealthRecord\":\""+hiddenValuesFor+"\"");
			}
			jsonObject.Remove("SSN");
			Assert.AreEqual("",PatientRows.WithHiddenValues(patient,HiddenValuesFor.SummaryOfCare)!.SSN,"the patient has none that the document could hold");
			Patient patientLab=PatientRows.WithHiddenValues(patient,HiddenValuesFor.LabOrder)!;
			Assert.AreEqual(2015,patientLab.Birthdate.Year);
			Assert.ThrowsExactly<ColumnNotKnownException>(() => patientLab.SSN,"a laboratory order has none");
			Assert.IsFalse(patient.IsBirthdateTold,"the row itself is as it was");
			//A lab case for a dental laboratory: whoever sends it may not see the birth date, and the laboratory gets it.
			OpenPmsDentalBusiness.LabCase labCase=new OpenPmsDentalBusiness.LabCase { LabCaseNum=4,PatNum=_patNumChild,Instructions="" };
			OpenPmsDentalBusiness.VendorDirect.Glidewell.GlidewellRegisterRequest glidewellRegisterRequest=OpenPmsDentalBusiness.VendorDirect.Glidewell.GlidewellLabCases.BuildRegisterRequest(labCase,
				OpenPmsDentalBusiness.VendorDirect.Glidewell.GlidewellLabCases.GetPatientToSend(_patNumChild),new OpenPmsDentalBusiness.Provider { StateLicense="LIC1" },OpenPmsDentalBusiness.VendorDirect.Glidewell.GlidewellScanner.ITero,
				new List<OpenPmsDentalBusiness.LabCaseProduct>());
			Assert.AreEqual("2015-03-02",glidewellRegisterRequest.PatientDateOfBirth);
			status=422;
			Assert.AreEqual(422,Assert.Throws<ApiException>(() => PatientRows.WithHiddenValues(patient,HiddenValuesFor.Visits)).Status);
		}

		///<summary>A text that somebody may write must not tell them what they may not see: the field stays as it is written, never a mask or 1/1/0001, and staff are told before the text is used.</summary>
		[TestMethod]
		public void ATextThatNamesAHiddenField_IsNotFilledIn_AndSaysSo() {
			const string TEXT="Dear [FName], born [Birthdate], [ssn]";
			Assert.AreEqual("Dear Cal, born "+new DateTime(2015,3,2).ToShortDateString()+", 000002222",Patients.ReplacePatient(TEXT,Patients.GetPat(_patNumChild)));
			Hide();
			Assert.AreEqual("Dear Cal, born [Birthdate], [ssn]",Patients.ReplacePatient(TEXT,Patients.GetPat(_patNumChild)));
			Userod userodWas=Security.CurUser;
			Pref? prefIdBefore=null;
			try {
				Security.CurUser=new Userod { UserNum=7,UserName="Example" };//without any right
				UserGroupAttaches.FillCacheFromTable(OpenPmsDentalBusiness.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> { new UserGroupAttach { UserGroupAttachNum=1,UserNum=7,UserGroupNum=1 } },"UserGroupAttach"));
				GroupPermissions.FillCacheFromTable(OpenPmsDentalBusiness.Crud.GroupPermissionCrud.ListToTable(new List<GroupPermission>(),"GroupPermission"));
				Assert.AreEqual("",Patients.GetHiddenFieldProblem("Dear [FName]"));
				Assert.AreEqual("This text names the birth date, which you may not see. Ask somebody who may, or take it out.",Patients.GetHiddenFieldProblem("[birthdate_yyyymmdd]"));
				Assert.AreEqual("the birth date and the Social Security number",Patients.GetHiddenFieldNamed(TEXT));
				OpenPmsDentalBusiness.Claim claim=new OpenPmsDentalBusiness.Claim { ClaimNum=5,ClaimIdentifier="KEPT/5" };
				prefIdBefore=Prefs.GetOne(nameof(PrefName.ClaimIdPrefix));
				Prefs.UpdateValueForKey(new Pref { PrefNum=prefIdBefore.PrefNum,PrefName=prefIdBefore.PrefName,ValueString="[Birthdate]/" });
				Assert.AreEqual(("","KEPT/5"),(Claims.ConvertClaimId(claim,Patients.GetPat(_patNumChild)),Claims.GetClaimIdToSend(claim,Patients.GetPat(_patNumChild))),"a clearinghouse is asked with the identifier that the claim has");
				ApiRouting.FuncIsReadRoutedOverride=null;
				Assert.AreEqual("",Patients.GetHiddenFieldNamed(TEXT),"read from the database, as before");
			}
			finally {
				Security.CurUser=userodWas;
				if(prefIdBefore!=null) {
					Prefs.UpdateValueForKey(prefIdBefore);
				}
				GroupPermissions.ClearCache();
				UserGroupAttaches.ClearCache();
			}
		}

		///<summary>What somebody types is known from then on.</summary>
		[TestMethod]
		public void WhatIsTyped_IsKnown() {
			Hide();
			Patient patient=Patients.GetPat(_patNumChild);
			patient.Birthdate=new DateTime(2015,3,2);
			patient.SSN="000003333";
			Assert.AreEqual("2015 000003333 True False",patient.Birthdate.Year+" "+patient.SSN+" "+patient.IsBirthdateTold+" "+patient.IsSsnMasked);
			Assert.AreEqual(Patients.DateToAge(new DateTime(2015,3,2)),patient.Age);
		}

		///<summary>A row of the database that has a mask for a number, as an import of long ago could store it, is no answer of the API: it is read as it is.</summary>
		[TestMethod]
		public void AStoredMask_IsATextLikeAnyOther() {
			Patient patient=new Patient { SSN="xxxxx1111" };
			Assert.AreEqual("xxxxx1111 False",patient.SSN+" "+patient.IsSsnMasked);
		}

		///<summary>The age that some answers tell beside the row counts, and no age says that there is no birth date.</summary>
		[TestMethod]
		public void AnAgeThatIsTold_Counts() {
			Hide();
			Patient patient=Patients.GetPat(_patNumChild);
			PatientEditReads.TakeAge(patient,11);
			Assert.AreEqual(11,patient.Age);
			Assert.ThrowsExactly<ColumnNotKnownException>(() => patient.Birthdate);
			patient=Patients.GetPat(_patNumChild);
			PatientEditReads.TakeAge(patient,null);
			Assert.AreEqual("1 0",patient.Birthdate.Year+" "+patient.Age);
		}

		///<summary>The age comes beside the columns, for every user.</summary>
		[TestMethod]
		public void AnAgeInTheAnswer_IsKnown_WhereTheBirthDateIsNot() {
			Hide();
			_server.Rows!.ChangeElsewhere(_table,_patNumChild,"AgeYears",11);
			Assert.AreEqual("11 False",Patients.GetPat(_patNumChild).Age+" "+Patients.GetPat(_patNumChild).IsBirthdateTold);
			_server.Rows.ChangeElsewhere(_table,_patNumChild,"AgeYears",null);
			Assert.AreEqual("0 True",Patients.GetPat(_patNumChild).Age+" "+Patients.GetPat(_patNumChild).IsBirthdateTold,"no age: there is no birth date");
		}

		///<summary>A letter that names neither field asks nothing for them, and one row with everything is handed on as it is.</summary>
		[TestMethod]
		public void OnlyWhatNeedsAHiddenValue_AsksForIt() {
			Patient patientWhole=Patients.GetPat(_patNumChild);
			Assert.AreSame(patientWhole,PatientRows.WithHiddenValues(patientWhole,HiddenValuesFor.Message));
			Assert.IsNull(PatientRows.WithHiddenValues(null,HiddenValuesFor.Message));
			Hide();
			Patient patient=Patients.GetPat(_patNumChild);
			TakeRequests();
			Assert.AreEqual("Dear Cal",Patients.ReplacePatient("Dear [FName]",patient));
			Assert.AreEqual(0,TakeRequests().Count);
			Assert.IsFalse(patient.IsBirthdateTold,"the row itself is as it was");
		}
		#endregion What the user may not see

		#region The class
		private static Patient MakeWhole() {
			return new Patient { PatNum=5,LName="Sample",FName="Gail",Birthdate=new DateTime(1970,5,4),SSN="000001111",Address="100 Example Street",SchedBeforeTime=new TimeSpan(9,0,0) };
		}

		private static string ToText(Patient patient) {
			return string.Join("|",TableColumns.GetFields(typeof(Patient)).Select(x => x.Name+"="+x.GetValue(patient)));
		}

		///<summary>Two columns are properties over a private field, as in Provider and Referral. For whoever reads the class by reflection (Crud, the row adapter, tables of rows, the logs) they are columns in their old
		///places, and the older remoting layer's XML and a copy have them.</summary>
		[TestMethod]
		public void TheTwoColumns_AreColumnsAsBefore_ByReflection_InXml_AndInACopy() {
			List<string> listNames=TableColumns.GetFields(typeof(Patient)).Select(x => x.Name).ToList();
			int place=listNames.IndexOf(nameof(Patient.Position));
			CollectionAssert.AreEqual(new[] { nameof(Patient.Birthdate),nameof(Patient.SSN),nameof(Patient.Address) },listNames.GetRange(place+1,3));
			Patient patient=MakeWhole();
			Assert.AreEqual(ToText(patient),ToText(patient.Copy()));
			XmlSerializer xmlSerializer=new XmlSerializer(typeof(Patient));
			using StringWriter stringWriter=new StringWriter();
			xmlSerializer.Serialize(stringWriter,patient);
			string xml=stringWriter.ToString();
			StringAssert.Contains(xml,"<SSN>000001111</SSN>");
			StringAssert.Contains(xml,"<Birthdate>1970-05-04T00:00:00</Birthdate>");
			using StringReader stringReader=new StringReader(xml);
			Assert.AreEqual(ToText(patient).Replace("|","\n|"),ToText((Patient)xmlSerializer.Deserialize(stringReader)!).Replace("|","\n|"));
			Assert.IsFalse(xml.Contains("IsBirthdateTold") || xml.Contains("SsnShown") || xml.Contains("AgeTold"),"what is no column is not sent");
		}

		///<summary>Reading past the property never fails: a row can be copied, compared and logged as it is.</summary>
		[TestMethod]
		public void ByReflection_AHiddenValueIsNoError() {
			Hide();
			Patient patient=Patients.GetPat(_patNumChild);
			Assert.AreEqual(DateTime.MinValue,TableColumns.GetField(typeof(Patient),nameof(Patient.Birthdate))!.GetValue(patient));
			Assert.AreEqual("xxxxx2222",TableColumns.GetField(typeof(Patient),nameof(Patient.SSN))!.GetValue(patient));
		}
		#endregion The class

		#region Many patients
		[TestMethod]
		public void ManyPatients_AreAskedTogether_InPieces() {
			List<long> listPatNums=Enumerable.Range(0,1100).Select(x => Add("Sample","Pat"+x,"1990-01-01","")).ToList();
			TakeRequests();
			List<Patient> listPatients=Patients.GetLimForPats(listPatNums.AsEnumerable().Reverse().Concat(new long[] { 0,listPatNums[0] }).ToList());
			CollectionAssert.AreEqual(listPatNums,listPatients.Select(x => x.PatNum).ToList(),"each once, by their numbers");
			Assert.AreEqual((1100+ApiTransport.ValuesPerCall-1)/ApiTransport.ValuesPerCall,TakeRequests().Count);
			Assert.AreEqual(0,Patients.GetLimForPats(new List<long>()).Count);
			Assert.AreEqual(0,TakeRequests().Count);
		}

		///<summary>The API's list is without deleted patients, and the database's is not: their names stand in old rows.</summary>
		[TestMethod]
		public void ADeletedPatient_IsFound_AndOnlyWhoIsMissingIsAskedForAgain() {
			List<Patient> listPatients=Patients.GetLimForPats(new List<long> { _patNumDeleted,_patNumChild,999999 });
			CollectionAssert.AreEqual(new[] { _patNumChild,_patNumDeleted },listPatients.Select(x => x.PatNum).ToList());
			List<string> listRequests=TakeRequests();
			Assert.AreEqual(2,listRequests.Count);
			StringAssert.Contains(listRequests[1],"PatStatus=Deleted");
			StringAssert.Contains(listRequests[1],"PatNums="+_patNumDeleted+",999999");
			Assert.AreEqual("Dee",Patients.GetPat(_patNumDeleted).FName);
		}
		#endregion Many patients

		#region Families
		private JsonObject MakeFamily(params long[] arrayPatNums) {
			return new JsonObject { ["Guarantor"]=_patNumGuarantor,["Members"]=new JsonArray(arrayPatNums.Select(x => {
				JsonObject jsonObject=_server.Rows!.Get(_table,x)!;
				_server.Rows.ColumnsLeftOut.ToList().ForEach(y => jsonObject.Remove(y));
				return (JsonNode?)jsonObject;
			}).ToArray()) };
		}

		///<summary>In the API's order: only it knows the ages that this user may not see.</summary>
		[TestMethod]
		public void OneFamily_IsOneQuestion_InTheApisOrder() {
			long patNumElder=Add("Sample","Eve","2010-03-02","",_patNumGuarantor);
			Hide();
			_server.FuncRaw=x => x.PathAndQuery.EndsWith("/patients/"+_patNumChild+"/Family",StringComparison.Ordinal)
				? new FakeRawAnswer { Body=System.Text.Encoding.UTF8.GetBytes(MakeFamily(_patNumGuarantor,patNumElder,_patNumChild).ToJsonString()) } : null;
			TakeRequests();
			Family family=Patients.GetFamily(_patNumChild);
			CollectionAssert.AreEqual(new[] { "GET /patients/"+_patNumChild+"/Family" },TakeRequests());
			CollectionAssert.AreEqual(new[] { _patNumGuarantor,patNumElder,_patNumChild },family.ListPats.Select(x => x.PatNum).ToList());
			Assert.IsTrue(family.ListPats.All(x => !x.IsBirthdateTold));
			Assert.AreEqual(0,Patients.GetFamily(0).ListPats.Length);
		}

		[TestMethod]
		public void SeveralFamilies_AreTwoQuestions_TheGuarantorFirst_ThenByAge() {
			long patNumElder=Add("Sample","Eve","2010-03-02","",_patNumGuarantor);
			long patNumOther=Add("Other","Ola","1960-01-01","");
			TakeRequests();
			List<Family> listFamilies=Patients.GetFamilies(new List<long> { _patNumChild,patNumElder,patNumOther });
			Assert.AreEqual(2,TakeRequests().Count);
			Assert.AreEqual(patNumOther+" | "+_patNumGuarantor+","+patNumElder+","+_patNumChild,string.Join(" | ",listFamilies.Select(x => string.Join(",",x.ListPats.Select(y => y.PatNum)))));
		}

		///<summary>A deleted patient is a family of his own, which a module may still show.</summary>
		[TestMethod]
		public void ADeletedPatientsFamily_IsThePatient() {
			Assert.AreEqual(_patNumDeleted,Patients.GetFamily(_patNumDeleted).ListPats.Single().PatNum);
			Assert.AreEqual(0,Patients.GetFamily(999999).ListPats.Length);
		}
		#endregion Families

		#region The switch
		///<summary>A save that still writes the tables itself works on the database's rows.</summary>
		[TestMethod]
		public void InsideKeepDirect_AndSwitchedOff_TheApiIsNotAsked() {
			using(PatientCalls.KeepDirect()) {
				Assert.IsFalse(PatientRows.IsOn());
			}
			Assert.IsTrue(PatientRows.IsOn());
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(PatientRows.IsOn());
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.IsFalse(PatientRows.IsOn(),"no area of this build is read through the API");
		}

		///<summary>Work that needs whole values keeps the database only for a user from whom the API hides one; for everybody else its patients come from the API.</summary>
		[TestMethod]
		public void KeepWhole_CountsOnlyForAUserFromWhomSomethingIsHidden() {
			Userod userodWas=Security.CurUser;
			try {
				Security.CurUser=new Userod { UserNum=7,UserName="Example" };
				UserGroupAttaches.FillCacheFromTable(OpenPmsDentalBusiness.Crud.UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> { new UserGroupAttach { UserGroupAttachNum=1,UserNum=7,UserGroupNum=1 } },"UserGroupAttach"));
				foreach((EnumPermType[] arrayRights,bool isApiAsked) in new[] { (new[] { EnumPermType.PatientDOBView,EnumPermType.PatientSSNView },true),(new[] { EnumPermType.PatientDOBView },false),
					(new[] { EnumPermType.PatientSSNView },false) })
				{
					GroupPermissions.FillCacheFromTable(OpenPmsDentalBusiness.Crud.GroupPermissionCrud.ListToTable(arrayRights.Select((x,i) => new GroupPermission { GroupPermNum=i+1,UserGroupNum=1,PermType=x }).ToList(),"GroupPermission"));
					using(PatientRows.KeepWhole(HiddenValuesFor.Claim)) {
						Assert.AreEqual(isApiAsked,PatientRows.IsOn(),string.Join(",",arrayRights));
					}
					Assert.IsTrue(PatientRows.IsOn(),"afterwards");
				}
			}
			finally {
				Security.CurUser=userodWas;
				GroupPermissions.ClearCache();
				UserGroupAttaches.ClearCache();
			}
		}
		#endregion The switch
	}
}
