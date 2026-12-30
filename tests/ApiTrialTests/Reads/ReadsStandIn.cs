// READS-G10: what stands in for the service in the tests of the reads: the fake OpenPMS API (tests/OpenPmsApiTests), here with answers made of the rows of the database that the program itself reads, by the rules
// of the specification as far as the reads of this folder need them. It shows that the trial works, and says nothing about the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsTestsShared;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn:IDisposable {
		private const string MARK="reads-stand-in";
		private static readonly ApiRowTable[] _arrayTables=new[] { ApiRowTables.Get<PatField>(),ApiRowTables.Get<EobAttach>(),ApiRowTables.Get<VaccinePat>(),ApiRowTables.Get<VaccineObs>(),ApiRowTables.Get<OpenPmsDentalBusiness.Procedure>(),
			ApiRowTables.Get<EhrMeasureEvent>(),ApiRowTables.Get<EhrNotPerformed>(),ApiRowTables.Get<EhrAmendment>(),ApiRowTables.Get<EhrCarePlan>(),ApiRowTables.Get<EhrAptObs>(),ApiRowTables.Get<MedicalOrder>(),ApiRowTables.Get<LabPanel>(),ApiRowTables.Get<LabResult>(),ApiRowTables.Get<EhrSummaryCcd>(),ApiRowTables.Get<MedicationPat>(),ApiRowTables.Get<EhrLab>(),ApiRowTables.Get<EhrLabImage>(),ApiRowTables.Get<EhrLabResult>(),ApiRowTables.Get<EhrCode>(),ApiRowTables.Get<Ucum>(),ApiRowTables.Get<OpenPmsDentalBusiness.PerioExam>(),ApiRowTables.Get<DrugUnit>(),ApiRowTables.Get<OpenPmsDentalBusiness.AllergyDef>(),
			ApiRowTables.Get<OpenPmsDentalBusiness.InsPlan>(),ApiRowTables.Get<OpenPmsDentalBusiness.Benefit>(),ApiRowTables.Get<OpenPmsDentalBusiness.InsSub>(),ApiRowTables.Get<OpenPmsDentalBusiness.PatPlan>(),
			ApiRowTables.Get<OpenPmsDentalBusiness.ClaimProc>(),ApiRowTables.Get<OpenPmsDentalBusiness.InsPending>(),
			ApiRowTables.Get<SupplyNeeded>(),ApiRowTables.Get<SupplyProcCode>(),ApiRowTables.Get<Equipment>() };
		private readonly FakeApiServer _fakeApiServer=ApiTestKit.StartServer();
		private readonly FakeReferenceDataApi _fakeReferenceDataApi=new FakeReferenceDataApi();
		private readonly TrialDatabaseAddress _trialDatabaseAddress;
		private readonly string _folder=Directory.CreateTempSubdirectory("opms-api-trial-stand-in-").FullName;
		private readonly object _lock=new object();
		private long _userNum;
		private bool _areListsFilled;
		///<summary>Who has the line of the report that is answered here. Not asked of the database: another test may have used it a minute ago, and its lines are none of this one's.</summary>
		private readonly HashSet<long> _hashSetUserNumsWithLine=new HashSet<long>();
		public EventsStandIn Events { get; }=new EventsStandIn(MARK);
		///<summary>Changes the finished answer of getReferenceData.</summary>
		public Action<JsonArray>? ActionOnLists { get; set; }
		///<summary>How much older than it is an answer says that it is.</summary>
		public Func<long>? FuncAsOfLess { get; set; }
		///<summary>Changes an answer before it goes out, by the operation's name: the fault that a test looks for.</summary>
		public Action<string,JsonObject>? ActionOnAnswer { get; set; }
		///<summary>Changes the rows of a list before they go out, by the list's name.</summary>
		public Action<string,JsonArray>? ActionOnList { get; set; }
		///<summary>Runs at each answer, with the operation's name and the user: what the service writes.</summary>
		public Action<string,long,MySqlConnection>? ActionWrite { get; set; }
		///<summary>True: refuses, whoever asks; false: answers anybody; null: by the user's permissions, as it must.</summary>
		public Func<string,bool?> FuncIsRefused { get; set; }=x => null;
		///<summary>What went wrong here, not in the trial.</summary>
		public List<string> Problems { get; }=new List<string>();

		public TrialDatabaseAddress Address => _trialDatabaseAddress;
		///<summary>What a side's process is given (SideProcess) so that it asks this service: several may stand in at the same time, each for a database of its own.</summary>
		public string PathSettings => Path.Combine(_folder,"trial-info.txt");

		///<summary>For all of them, and as long as the tests run.</summary>
		static ReadsStandIn() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
		}

		public ReadsStandIn(TrialDatabaseAddress trialDatabaseAddress) {
			_trialDatabaseAddress=trialDatabaseAddress;
			_fakeApiServer.TimeZone=TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id,out string? ianaId) ? ianaId : TimeZoneInfo.Local.Id;
			_fakeApiServer.ReferenceLists=_fakeReferenceDataApi;
			SystemPart systemPart=new SystemPart { Name="reads",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/reads",Since="1.0",Operations=ReadLists.All.SelectMany(x => x.Operations).Select(x => x.OperationId).Distinct().ToList() });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/events",Since="1.0",Operations=new List<string> { ApiOperations.StreamEvents.OperationId },Features=new List<string> { "Position" } });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/definitions",Since="1.0",Operations=new List<string> { ApiOperations.CreateDefinition.OperationId,
				ApiOperations.GetDefinition.OperationId,ApiOperations.DeleteDefinition.OperationId } });
			_fakeApiServer.ListPartsExtra.Add(systemPart);
			_fakeApiServer.FuncRaw=Answer;
			_fakeApiServer.Events=Events.Api;
			_fakeApiServer.AsOf=Events.GetAsOf();
			_fakeReferenceDataApi.ActionOnItems=x => ActionOnLists?.Invoke(x);
			WriteSettings();
		}

		///<summary>From now on the capabilities are without it, as those of an older service.</summary>
		public void LeaveOut(string operationId) {
			_fakeApiServer.ListPartsExtra.Last().Resources[0].Operations!.Remove(operationId);
		}

		public void Dispose() {
			Events.Dispose();
			_fakeApiServer.Dispose();
			Directory.Delete(_folder,recursive:true);
		}

		///<summary>As the service's kit writes it.</summary>
		private void WriteSettings() {
			string pathCa=Path.Combine(_folder,"ca.pem");
			File.WriteAllText(pathCa,ApiTestKit.Pki.Ca.ExportCertificatePem());
			string pathClient=Path.Combine(_folder,"client.pfx");
			File.WriteAllBytes(pathClient,ApiTestKit.Pki.ClientPfx);
			File.WriteAllLines(PathSettings,new[] { "ApiAddress="+_fakeApiServer.Address,"DatabaseServer="+_trialDatabaseAddress.Host+":"+_trialDatabaseAddress.Port.ToString(CultureInfo.InvariantCulture),
				"DatabaseUser="+_trialDatabaseAddress.User,"DatabasePassword="+_trialDatabaseAddress.Password,"DatabaseDirect="+_trialDatabaseAddress.Name,"DatabaseDirectMark="+MARK+"-direct",
				"DatabaseRouted="+_trialDatabaseAddress.Name,"DatabaseRoutedMark="+MARK,"CertificateAuthority="+pathCa,"ClientCertificate="+pathClient,"ClientCertificatePassword="+TestPki.PfxPassword,
				"ImagesDirect="+_folder,"Images="+_folder });
		}

		#region Which operation, and for whom
		///<summary>Null: the fake API answers it itself (health, sessions, capabilities, the lists filled here).</summary>
		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			recordedRequest.DictHeadersAnswer["openpms-trial"]=MARK;
			recordedRequest.DictHeadersAnswer["openpms-trial-waiting"]="0";
			string[] arrayParts=recordedRequest.PathAndQuery.Split('?');
			string path=arrayParts[0].StartsWith("/api/v1",StringComparison.Ordinal) ? arrayParts[0].Substring("/api/v1".Length) : arrayParts[0];
			try {
				lock(_lock) {
					if(recordedRequest.Method=="POST" && path=="/auth/sessions") {
						_userNum=(long)JsonNode.Parse(recordedRequest.Body)!["UserNum"]!;
						_areListsFilled=false;
						return null;
					}
					_fakeApiServer.AsOf=Events.GetAsOf(FuncAsOfLess?.Invoke()??0);
					if(path.StartsWith("/definitions",StringComparison.Ordinal)) {
						return AnswerDefinition(recordedRequest,path);
					}
					ApiOperation? apiOperation=ReadLists.All.SelectMany(x => x.Operations).FirstOrDefault(x => x.Method==recordedRequest.Method && System.Text.RegularExpressions.Regex.IsMatch(path,"^"+System.Text.RegularExpressions.Regex.Replace(x.PathTemplate,@"\{\w+Num\}","[0-9]+").Replace("{Report}","[A-Za-z]+")+"$"))
						??GetPlainByKey(recordedRequest.Method,path);
					if(apiOperation==null) {
						return null;
					}
					using MySqlConnection mySqlConnection=Open();
					if(FuncIsRefused(apiOperation.OperationId)??!HasRight(mySqlConnection,apiOperation==ApiOperations.ShowPatientField ? GetRightToShow(recordedRequest) : apiOperation.Permission)) {
						return MakeAnswer(403,new JsonObject { ["type"]="https://api.example.com/problems/forbidden",["title"]="Not allowed.",["status"]=403,["code"]="forbidden",["instance"]="req-reads-1" },
							"application/problem+json");
					}
					ActionWrite?.Invoke(apiOperation.OperationId,_userNum,mySqlConnection);
					if(apiOperation==ApiOperations.GetReferenceData) {
						if(!_areListsFilled) {//once for each session: nothing changes them meanwhile
							FillLists(mySqlConnection);
							_areListsFilled=true;
						}
						return null;
					}
					Dictionary<string,string> dictQuery=arrayParts.Skip(1).SelectMany(x => x.Split('&')).Select(x => x.Split('=')).ToDictionary(x => Uri.UnescapeDataString(x[0]),x => Uri.UnescapeDataString(x[1]),
						StringComparer.Ordinal);
					JsonObject jsonObject=apiOperation==ApiOperations.GetAppointmentPeriod ? MakePeriod(mySqlConnection,dictQuery)
						: apiOperation==ApiOperations.GetWaitingRoom ? new JsonObject { ["Covers"]=MakeCovers(),["Items"]=GetWaiting(mySqlConnection) }
						: apiOperation==ApiOperations.ShowPatientField ? ShowField(mySqlConnection,recordedRequest,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture))
						: apiOperation==ApiOperations.GetInsPlansToChoose ? MakePlansToChoose(mySqlConnection,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture))
						: apiOperation==ApiOperations.RunReport ? RunAdjustments(mySqlConnection,recordedRequest,path)
						: apiOperation==ApiOperations.ShowProgramLinkCredentials ? ShowCredentials(mySqlConnection,recordedRequest,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture))
						: apiOperation==ApiOperations.GetQuickBooksOnline ? new JsonObject { ["State"]="NotConnected",["CompanyName"]=null,["Environment"]="Production",["ExpiresAt"]=null }
						: apiOperation==ApiOperations.GetPostcards ? MakePostcards(mySqlConnection,dictQuery)
						: apiOperation==ApiOperations.ListCreditCardsStoredAtXCharge ? ListXChargeCards(mySqlConnection)
						: apiOperation==ApiOperations.ShowCreditCardXChargeToken ? ShowXChargeToken(mySqlConnection,long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture))
						: apiOperation==ApiOperations.ListProceduresReferred ? MakeReferred(mySqlConnection,dictQuery)
						: apiOperation==ApiOperations.CountUnusedInsPlans ? new JsonObject { ["Count"]=GetNums(mySqlConnection,"SELECT COUNT(*) FROM insplan LEFT JOIN inssub ON inssub.PlanNum=insplan.PlanNum "
							+"WHERE inssub.InsSubNum IS NULL AND insplan.IsHidden=0")[0] }
						: apiOperation==ApiOperations.GetErasOfClaims ? MakeErasOfClaims(mySqlConnection,recordedRequest.Body)
						: apiOperation==ApiOperations.ListUserodApptViews ? MakeUserViews(mySqlConnection,dictQuery)
						: AnswerInsPayments(mySqlConnection,apiOperation,path,dictQuery)??AnswerAccountPayments(mySqlConnection,apiOperation,path,dictQuery)??AnswerPayPlans(mySqlConnection,apiOperation,path,dictQuery)??AnswerOrtho(mySqlConnection,apiOperation,path,dictQuery)??AnswerEhr(mySqlConnection,apiOperation,dictQuery)??AnswerPlain(mySqlConnection,apiOperation,path,dictQuery)??MakePage(mySqlConnection,_arrayTables.Single(x => x.List!.OperationId==apiOperation.OperationId),dictQuery);
					if(jsonObject["code"]!=null) {
						return MakeAnswer((int)jsonObject["status"]!,jsonObject,"application/problem+json");
					}
					ActionOnAnswer?.Invoke(apiOperation.OperationId,jsonObject);
					return MakeAnswer(200,jsonObject,"application/json");
				}
			}
			catch(Exception ex) {//the test ends with all of them; the trial goes on, so that one run says everything that is missing here
				Problems.Add(path+": "+ex);
				return MakeAnswer(500,new JsonObject { ["type"]="https://api.example.com/problems/stand_in",["title"]="The stand-in has no answer.",["status"]=500,["code"]="stand_in",["instance"]="req-reads-1" },"application/problem+json");
			}
		}

		private static string GetRightToShow(RecordedRequest recordedRequest) {
			return ((string?)JsonNode.Parse(recordedRequest.Body)!["Field"]=="SSN" ? EnumPermType.PatientSSNView : EnumPermType.PatientDOBView).ToString();
		}

		///<summary>The line first, then the value.</summary>
		private JsonObject ShowField(MySqlConnection mySqlConnection,RecordedRequest recordedRequest,long patNum) {
			bool isSsn=(string?)JsonNode.Parse(recordedRequest.Body)!["Field"]=="SSN";
			using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)(isSsn ? EnumPermType.PatientSSNView : EnumPermType.PatientDOBView)
				+","+_userNum+",NOW(),'"+(isSsn ? "Social Security Number" : "Date of birth")+" unmasked in Family Module',"+patNum+")",mySqlConnection);
			mySqlCommand.ExecuteNonQuery();
			DataRow dataRow=GetTable(mySqlConnection,"SELECT SSN,Birthdate FROM patient WHERE PatNum="+patNum).Rows[0];
			return isSsn ? new JsonObject { ["SSN"]=(string)dataRow["SSN"] } : new JsonObject { ["Birthdate"]=ToDate((DateTime)dataRow["Birthdate"]) };
		}

		///<summary>The subscriptions that somebody of the family has or is covered by.</summary>
		private static JsonObject MakePlansToChoose(MySqlConnection mySqlConnection,long patNum) {
			string family="(SELECT PatNum FROM patient WHERE Guarantor=(SELECT Guarantor FROM patient WHERE PatNum="+patNum+"))";
			DataTable table=GetTable(mySqlConnection,"SELECT inssub.InsSubNum,inssub.PlanNum,Subscriber,patient.PatNum,LName,FName,Preferred,MiddleI,insplan.PlanNum AS PlanThere,insplan.IsHidden AS PlanHidden,insplan.CarrierNum,CarrierName,ClaimFormNum,IsMedical,"
				+"DateEffective,DateTerm,(SELECT COUNT(*) FROM patplan WHERE patplan.InsSubNum=inssub.InsSubNum) AS Uses,EXISTS(SELECT 1 FROM patplan WHERE patplan.InsSubNum=inssub.InsSubNum AND PatNum="+patNum+") AS IsOfPatient "
				+"FROM inssub LEFT JOIN patient ON patient.PatNum=Subscriber LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum LEFT JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				+"WHERE Subscriber IN "+family+" OR inssub.InsSubNum IN (SELECT InsSubNum FROM patplan WHERE PatNum IN "+family+")");
			long ToLong(object value) => value==DBNull.Value ? 0 : Convert.ToInt64(value,CultureInfo.InvariantCulture);
			string? ToDay(object value) => value==DBNull.Value || ((DateTime)value).Year<1880 ? null : ToDate((DateTime)value);
			return new JsonObject { ["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },["ServerDateTime"]="2026-12-01T00:00:00Z",
				["PatPlans"]=ToArray(GetRows<PatPlan>(mySqlConnection,"SELECT * FROM patplan WHERE PatNum="+patNum+" ORDER BY Ordinal,PatPlanNum").Select(x => new JsonObject { ["PatPlanNum"]=x.PatPlanNum,
					["Ordinal"]=(int)x.Ordinal,["InsSubNum"]=x.InsSubNum,["Relationship"]=x.Relationship.ToString() })),
				["InsSubs"]=ToArray(table.Rows.Cast<DataRow>().OrderBy(x => ToDay(x["DateEffective"])??"",StringComparer.Ordinal).ThenBy(x => ToLong(x["InsSubNum"])).Select(x => new JsonObject {
					["InsSubNum"]=ToLong(x["InsSubNum"]),["PlanNum"]=ToLong(x["PlanNum"]),["Subscriber"]=ToLong(x["Subscriber"]),
					["SubscriberName"]=x["PatNum"]==DBNull.Value ? null : new JsonObject { ["PatNum"]=ToLong(x["PatNum"]),["LName"]=x["LName"].ToString(),["FName"]=x["FName"].ToString(),["Preferred"]=x["Preferred"].ToString(),
						["MiddleI"]=x["MiddleI"].ToString() },
					["CarrierNum"]=ToKey(ToLong(x["CarrierNum"])),["CarrierName"]=x["CarrierName"].ToString(),["ClaimFormNum"]=ToKey(ToLong(x["ClaimFormNum"])),["IsMedical"]=ToLong(x["IsMedical"])!=0,
					["DateEffective"]=ToDay(x["DateEffective"]),["DateTerm"]=ToDay(x["DateTerm"]),["IsOfPatient"]=ToLong(x["IsOfPatient"])!=0,["PatPlanCount"]=ToLong(x["Uses"]),
					["IsPlanGone"]=x["PlanThere"]==DBNull.Value,["IsPlanHidden"]=ToLong(x["PlanHidden"])!=0 })) };
		}

		///<summary>The one report that is answered here: the others' answers are those of tests/BPROCTests (ReportsByApi*DbTests). The line of the Audit Trail first, one within an hour.</summary>
		private JsonObject RunAdjustments(MySqlConnection mySqlConnection,RecordedRequest recordedRequest,string path) {
			if(path!="/reports/Adjustments/Run") {
				throw new NotSupportedException(path);
			}
			if(_hashSetUserNumsWithLine.Add(_userNum)) {
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText) VALUES ("+(int)EnumPermType.Reports+","+_userNum+",NOW(),'Adjustments report run.')",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			ReportRunRequest reportRunRequest=JsonSerializer.Deserialize<ReportRunRequest>(recordedRequest.Body,ApiJson.Options)!;
			List<long>? listAdjTypes=reportRunRequest.Options is JsonElement jsonElement && jsonElement.TryGetProperty("AdjTypes",out JsonElement jsonElementTypes) ? jsonElementTypes.Deserialize<List<long>>() : null;
			string where="";
			if(!HasRight(mySqlConnection,nameof(EnumPermType.ReportDailyAllProviders))) {
				where+=" AND adjustment.ProvNum=(SELECT ProvNum FROM userod WHERE UserNum="+_userNum+")";
			}
			if(reportRunRequest.ProvNums!=null) {
				where+=" AND adjustment.ProvNum IN ("+Join(reportRunRequest.ProvNums)+")";
			}
			if(reportRunRequest.ClinicNums!=null) {//0 is what has none, also with -1
				where+=" AND GREATEST(adjustment.ClinicNum,0) IN ("+Join(reportRunRequest.ClinicNums)+")";
			}
			if(IsLimited(mySqlConnection)) {//theirs, and what has no clinic (READS-REPORTS, section 5)
				where+=" AND (adjustment.ClinicNum<=0 OR adjustment.ClinicNum IN "+GetClinics()+")";
			}
			if(listAdjTypes!=null) {
				where+=" AND AdjType IN ("+Join(listAdjTypes)+")";
			}
			ReportStandInTable reportStandInTable=new ReportStandInTable("Adjustments","","Date:Date","Patient:Text","ProvNum:Provider","ClinicNum:Clinic","AdjType:Definition","AdjNote:Text","Amount:Money:Sum");
			DataTable table=GetTable(mySqlConnection,"SELECT AdjDate,LName,FName,MiddleI,adjustment.ProvNum,adjustment.ClinicNum,AdjType,AdjNote,AdjAmt FROM adjustment "
				+"LEFT JOIN patient ON patient.PatNum=adjustment.PatNum WHERE AdjDate BETWEEN '"+reportRunRequest.DateFrom?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"' AND '"
				+reportRunRequest.DateTo?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"'"+where+" ORDER BY AdjDate,AdjNum");
			foreach(DataRow dataRow in table.Rows) {
				object? OrNull(string column) => Convert.ToInt64(dataRow[column],CultureInfo.InvariantCulture)<=0 ? null : dataRow[column];
				string note=dataRow["AdjNote"].ToString()!;
				reportStandInTable.Add(dataRow["AdjDate"],dataRow["LName"]==DBNull.Value ? null : (dataRow["LName"]+", "+dataRow["FName"]+" "+dataRow["MiddleI"]).TrimEnd(),OrNull("ProvNum"),OrNull("ClinicNum"),dataRow["AdjType"],note=="" ? null : note,
					Convert.ToDecimal(dataRow["AdjAmt"],CultureInfo.InvariantCulture));
			}
			return ReportStandIn.MakeRun("Adjustments",new[] { reportStandInTable });
		}

		///<summary>The line first, then the credentials. The settings of the scratch database are stored as they were typed.</summary>
		///<summary>No account is entered in the trial's database. The return address is the clinic's own, or the practice's while the clinic has none.</summary>
		private static JsonObject MakePostcards(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			long clinicNum=dictQuery.TryGetValue("ClinicNum",out string? text) ? long.Parse(text,CultureInfo.InvariantCulture) : 0;
			DataTable table=GetTable(mySqlConnection,"SELECT Description,Address,Address2,City,State,Zip FROM clinic WHERE TRIM(Address)!='' AND ClinicNum="+clinicNum
				+" AND EXISTS(SELECT 1 FROM preference WHERE PrefName='EasyNoClinics' AND ValueString='0')");
			string[] arrayAddress=table.Rows.Count>0 ? table.Rows[0].ItemArray.Select(x => (x as string??"").Trim()).ToArray()
				: new[] { "PracticeTitle","PracticeAddress","PracticeAddress2","PracticeCity","PracticeST","PracticeZip" }
					.Select(x => (string)GetTable(mySqlConnection,"SELECT ValueString FROM preference WHERE PrefName='"+x+"'").Rows[0][0]).Select(x => x.Trim()).ToArray();
			return new JsonObject { ["IsConfigured"]=false,["Environment"]="Sandbox",["IsAgreementOnFile"]=false,["DefaultMailClass"]="FirstClass",["OpenOrders"]=new JsonArray(),
				["ReturnAddress"]=AdvertisingPostcards.DescribeReturnAddress(new OpenPmsDentalBusiness.PostcardMania.PcmReturnAddress { Company=arrayAddress[0],Address=arrayAddress[1],Address2=arrayAddress[2],
					City=arrayAddress[3],State=arrayAddress[4],ZipCode=arrayAddress[5] }) };
		}

		private JsonObject ShowCredentials(MySqlConnection mySqlConnection,RecordedRequest recordedRequest,long programNum) {
			long clinicNum=(long)JsonNode.Parse(recordedRequest.Body)!["ClinicNum"]!;
			string progName=(string)GetTable(mySqlConnection,"SELECT ProgName FROM program WHERE ProgramNum="+programNum).Rows[0][0];
			WriteLine(mySqlConnection,EnumPermType.Setup,0,"Program link credentials read: "+progName+", for "+(clinicNum==0 ? "the practice" : (string)GetTable(mySqlConnection,"SELECT Description FROM clinic WHERE ClinicNum="+clinicNum).Rows[0][0])+".");
			string password=(string)GetTable(mySqlConnection,"SELECT PropertyValue FROM programproperty WHERE PropertyDesc IN ('Password','UserPassword') AND ProgramNum="+programNum).Rows[0][0];
			return new JsonObject { ["ProgName"]=progName,["ClinicNum"]=clinicNum,["Password"]=password };
		}

		private JsonObject ListXChargeCards(MySqlConnection mySqlConnection) {
			JsonArray jsonArray=new JsonArray();
			foreach(DataRow dataRow in GetTable(mySqlConnection,"SELECT CreditCardNum,creditcard.PatNum,LName,FName,CCNumberMasked,CCExpiration,CCSource FROM creditcard INNER JOIN patient ON patient.PatNum=creditcard.PatNum "
				+"WHERE CCSource IN ("+(int)CreditCardSource.XServer+","+(int)CreditCardSource.XServerPayConnect+") AND (XChargeToken!='' OR PayConnectToken!='') ORDER BY CreditCardNum").Rows)
			{
				jsonArray.Add(new JsonObject { ["CreditCardNum"]=Convert.ToInt64(dataRow["CreditCardNum"]),["PatNum"]=Convert.ToInt64(dataRow["PatNum"]),["LName"]=(string)dataRow["LName"],["FName"]=(string)dataRow["FName"],
					["CCNumberMasked"]=(string)dataRow["CCNumberMasked"],["CCExpiration"]=ToDate((DateTime)dataRow["CCExpiration"]),
					["CCSource"]=((CreditCardSource)Convert.ToInt32(dataRow["CCSource"])).ToString() });
			}
			return new JsonObject { ["Items"]=jsonArray,["Count"]=jsonArray.Count,["ServerDateTime"]="2026-12-29T12:00:00Z" };
		}

		private JsonObject ShowXChargeToken(MySqlConnection mySqlConnection,long creditCardNum) {
			DataRow dataRow=GetTable(mySqlConnection,"SELECT PatNum,CCNumberMasked,XChargeToken FROM creditcard WHERE CreditCardNum="+creditCardNum).Rows[0];
			string token=(string)dataRow["XChargeToken"];
			if(token=="") {
				return new JsonObject { ["type"]="https://api.example.com/problems/no_token",["title"]="X-Charge holds no token.",["status"]=409,["code"]="no_token",["instance"]="req-reads-2" };
			}
			WriteLine(mySqlConnection,EnumPermType.Setup,Convert.ToInt64(dataRow["PatNum"]),"X-Charge token shown: "+(string)dataRow["CCNumberMasked"]+".");
			return new JsonObject { ["Token"]=token };
		}

		private void WriteLine(MySqlConnection mySqlConnection,EnumPermType permType,long patNum,string logText) {
			using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)permType+","+_userNum+",NOW(),@LogText,"+patNum+")",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@LogText",logText);
			mySqlCommand.ExecuteNonQuery();
		}

		///<summary>Two on a page, however many are asked for, so that the next page is asked for too.</summary>
		private JsonObject MakeReferred(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			string sql="FROM refattach,referral,procedurelog,patient WHERE refattach.ReferralNum=referral.ReferralNum AND refattach.ProcNum=procedurelog.ProcNum AND patient.PatNum=procedurelog.PatNum "
				+"AND RefDate BETWEEN '"+dictQuery["DateFrom"]+"' AND '"+dictQuery["DateTo"]+"'"+(dictQuery["WithCompleted"]=="true" ? "" : " AND DateProcComplete<'1880-01-01'")
				+(IsLimited(mySqlConnection) ? " AND (patient.ClinicNum<=0 OR patient.ClinicNum IN "+GetClinics()+")" : "");
			JsonArray jsonArray=new JsonArray();
			foreach(DataRow dataRow in GetTable(mySqlConnection,"SELECT refattach.*,procedurelog.CodeNum,patient.LName PatLName,patient.FName PatFName,patient.MiddleI,patient.Preferred,referral.LName,referral.FName,"
				+"referral.MName "+sql+" ORDER BY RefDate,RefAttachNum LIMIT "+dictQuery["Offset"]+",2").Rows)
			{
				DateTime dateDone=(DateTime)dataRow["DateProcComplete"];
				jsonArray.Add(new JsonObject { ["RefAttachNum"]=(long)dataRow["RefAttachNum"],["ReferralNum"]=(long)dataRow["ReferralNum"],["PatNum"]=(long)dataRow["PatNum"],["ProcNum"]=(long)dataRow["ProcNum"],
					["CodeNum"]=(long)dataRow["CodeNum"],["RefDate"]=ToDate((DateTime)dataRow["RefDate"]),["DateProcComplete"]=dateDone.Year<1880 ? null : ToDate(dateDone),["Note"]=dataRow["Note"].ToString(),
					["RefType"]=((ReferralType)Convert.ToInt32(dataRow["RefType"],CultureInfo.InvariantCulture)).ToString(),
					["RefToStatus"]=((ReferralToStatus)Convert.ToInt32(dataRow["RefToStatus"],CultureInfo.InvariantCulture)).ToString(),
					["LName"]=dataRow["PatLName"].ToString(),["FName"]=dataRow["PatFName"].ToString(),["MiddleI"]=dataRow["MiddleI"].ToString(),["Preferred"]=dataRow["Preferred"].ToString(),
					["ReferralLName"]=dataRow["LName"].ToString(),["ReferralFName"]=dataRow["FName"].ToString(),["ReferralMName"]=dataRow["MName"].ToString(),["ETag"]="" });
			}
			return new JsonObject { ["Covers"]=MakeCovers(),["Count"]=GetNums(mySqlConnection,"SELECT COUNT(*) "+sql)[0],["Items"]=jsonArray,["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}

		///<summary>Adds one, reads it or deletes it, and tells of it.</summary>
		private FakeRawAnswer AnswerDefinition(RecordedRequest recordedRequest,string path) {
			using MySqlConnection mySqlConnection=Open();
			long defNum;
			if(recordedRequest.Method=="POST") {
				JsonNode jsonNode=JsonNode.Parse(recordedRequest.Body)!;
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO definition (Category,ItemOrder,ItemName,ItemValue,ItemColor,IsHidden,Supp) VALUES (@Category,999,@ItemName,'',0,0,'')",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@Category",(int)Enum.Parse<DefCat>((string)jsonNode["Category"]!));
				mySqlCommand.Parameters.AddWithValue("@ItemName",(string)jsonNode["ItemName"]!);
				mySqlCommand.ExecuteNonQuery();
				defNum=mySqlCommand.LastInsertedId;
				NoteChange("definition.created",defNum);
			}
			else {
				defNum=long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
				if(recordedRequest.Method=="DELETE") {
					using MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM definition WHERE DefNum="+defNum,mySqlConnection);
					mySqlCommand.ExecuteNonQuery();
					NoteChange("definition.deleted",defNum);
					FakeRawAnswer fakeRawAnswerDeleted=MakeAnswer(204,new JsonObject(),"application/json");
					fakeRawAnswerDeleted.Body=Array.Empty<byte>();
					return fakeRawAnswerDeleted;
				}
			}
			FakeRawAnswer fakeRawAnswer=MakeAnswer(recordedRequest.Method=="POST" ? 201 : 200,new JsonObject { ["DefNum"]=defNum,["Category"]=DefCat.SupplyCats.ToString(),["ItemOrder"]=999,["ItemName"]="Trial",["ItemValue"]="",
				["ItemColor"]=0,["IsHidden"]=false,["Supp"]="" },"application/json");
			fakeRawAnswer.DictHeaders["ETag"]="\"1\"";
			return fakeRawAnswer;
		}

		private void NoteChange(string type,long defNum) {
			_areListsFilled=false;
			Events.Change(type,"definition",defNum);
			_fakeApiServer.AsOf=Events.GetAsOf();
		}

		private FakeRawAnswer MakeAnswer(int status,JsonObject jsonObject,string contentType) {
			FakeRawAnswer fakeRawAnswer=new FakeRawAnswer { Status=status,ContentType=contentType,Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
			fakeRawAnswer.DictHeaders["openpms-trial"]=MARK;
			fakeRawAnswer.DictHeaders["openpms-trial-waiting"]="0";
			fakeRawAnswer.DictHeaders["Openpms-As-Of"]=_fakeApiServer.AsOf;
			return fakeRawAnswer;
		}

		private MySqlConnection Open() {
			MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply("Server="+_trialDatabaseAddress.Host+";Port="+_trialDatabaseAddress.Port.ToString(CultureInfo.InvariantCulture)+";User ID="+_trialDatabaseAddress.User
				+";Password="+_trialDatabaseAddress.Password+";Database="+_trialDatabaseAddress.Name+";Treat Tiny As Boolean=false;Convert Zero Datetime=true"));
			mySqlConnection.Open();
			return mySqlConnection;
		}

		private bool HasRight(MySqlConnection mySqlConnection,string permission) {
			string[] arrayTypes=permission.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(x => ((int)Enum.Parse<EnumPermType>(x)).ToString(CultureInfo.InvariantCulture)).ToArray();
			return arrayTypes.Length==0 || GetNums(mySqlConnection,"SELECT COUNT(*) FROM grouppermission INNER JOIN usergroupattach ON usergroupattach.UserGroupNum=grouppermission.UserGroupNum WHERE UserNum="+_userNum
				+" AND PermType IN ("+string.Join(",",arrayTypes)+")")[0]>0;
		}
		#endregion Which operation, and for whom

		#region Rows
		private static DataTable GetTable(MySqlConnection mySqlConnection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			using MySqlDataAdapter mySqlDataAdapter=new MySqlDataAdapter(mySqlCommand);
			DataTable table=new DataTable();
			mySqlDataAdapter.Fill(table);
			return table;
		}

		private static List<long> GetNums(MySqlConnection mySqlConnection,string command) {
			using DataTable table=GetTable(mySqlConnection,command);
			return table.Rows.Cast<DataRow>().Select(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture)).ToList();
		}

		private static List<TableBase> GetRows(MySqlConnection mySqlConnection,Type type,string command) {
			using DataTable table=GetTable(mySqlConnection,command);
			object listRows=type.Assembly.GetType("OpenPmsDentalBusiness.Crud."+type.Name+"Crud",throwOnError:true)!.GetMethod("TableToList",new[] { typeof(DataTable) })!.Invoke(null,new object[] { table })!;
			return ((System.Collections.IEnumerable)listRows).Cast<TableBase>().ToList();
		}

		private static List<T> GetRows<T>(MySqlConnection mySqlConnection,string command) where T:TableBase {
			return GetRows(mySqlConnection,typeof(T),command).Cast<T>().ToList();
		}

		///<summary>By the filters that the reads use: a column, or many values of one (PatNums).</summary>
		///<summary>PatNum and PatNums are the same column, as are Status and Statuses.</summary>
		private static string GetColumn(ApiRowTable apiRowTable,string filter) {
			return new[] { filter,filter.Substring(0,filter.Length-1),filter.Substring(0,filter.Length-2) }.First(x => apiRowTable.Columns.Any(y => y.Name==x));
		}

		///<summary>A text, a number, or a choice by its name (Status=Received), as it stands in a question.</summary>
		private static string ToSql(ApiRowTable apiRowTable,string filter,string value) {
			return TableColumns.GetField(apiRowTable.TypeRow,GetColumn(apiRowTable,filter))!.FieldType==typeof(string) ? "'"+MySqlConnector.MySqlHelper.EscapeString(value)+"'" : ToNumber(apiRowTable,filter,value).ToString(CultureInfo.InvariantCulture);
		}

		private static long ToNumber(ApiRowTable apiRowTable,string filter,string value) {
			if(long.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out long number)) {
				return number;
			}
			Type type=TableColumns.GetField(apiRowTable.TypeRow,GetColumn(apiRowTable,filter))!.FieldType;
			return type==typeof(bool) ? (bool.Parse(value) ? 1 : 0) : Convert.ToInt64(Enum.Parse(type,value),CultureInfo.InvariantCulture);
		}

		///<summary>One row by its number. Null: the operation is no such one.</summary>
		private static JsonObject? MakeRow(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path) {
			ApiRowTable? apiRowTable=_arrayTables.FirstOrDefault(x => x.Get?.OperationId==apiOperation.OperationId);
			if(apiRowTable==null) {
				return null;
			}
			TableBase? row=GetRows(mySqlConnection,apiRowTable.TypeRow,"SELECT * FROM "+apiRowTable.TableName+" WHERE "+apiRowTable.Key+"="+long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture)).FirstOrDefault();
			return row==null ? MakeGone() : ApiRowValues.ToJson(apiRowTable,row);
		}

		private static JsonObject MakePage(MySqlConnection mySqlConnection,ApiRowTable apiRowTable,Dictionary<string,string> dictQuery) {
			string where=string.Concat(dictQuery.Where(x => x.Key!="Limit" && x.Key!="Offset").Select(x => " AND "+GetColumn(apiRowTable,x.Key)
				+" IN ("+string.Join(",",x.Value.Split(',').Select(y => ToSql(apiRowTable,x.Key,y)))+")"));
			int limit=dictQuery.TryGetValue("Limit",out string? textLimit) ? int.Parse(textLimit,CultureInfo.InvariantCulture) : 1000;
			int offset=dictQuery.TryGetValue("Offset",out string? textOffset) ? int.Parse(textOffset,CultureInfo.InvariantCulture) : 0;
			List<TableBase> listRows=GetRows(mySqlConnection,apiRowTable.TypeRow,"SELECT * FROM "+apiRowTable.TableName+" WHERE TRUE"+where+" ORDER BY "+apiRowTable.Key+" LIMIT "+(limit+1)+" OFFSET "+offset);
			return new JsonObject { ["Items"]=new JsonArray(listRows.Take(limit).Select(x => (JsonNode?)ApiRowValues.ToJson(apiRowTable,x)).ToArray()),
				["Next"]=listRows.Count>limit ? "/api/v1"+apiRowTable.Collection+"?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}

		private static JsonObject MakeUserViews(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			List<UserodApptView> listUserodApptViews=GetRows<UserodApptView>(mySqlConnection,"SELECT * FROM userodapptview WHERE UserNum="+long.Parse(dictQuery["UserNum"],CultureInfo.InvariantCulture)
				+" AND ClinicNum="+long.Parse(dictQuery["ClinicNum"],CultureInfo.InvariantCulture));
			return new JsonObject { ["Items"]=ToArray(listUserodApptViews.Select(x => new JsonObject { ["UserodApptViewNum"]=x.UserodApptViewNum,["UserNum"]=x.UserNum,["ClinicNum"]=ToKey(x.ClinicNum),
				["ApptViewNum"]=ToKey(x.ApptViewNum) })),["Next"]=null,["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}

		private void FillLists(MySqlConnection mySqlConnection) {
			foreach(ApiReferenceList apiReferenceList in ApiReferenceLists.All) {
				_fakeReferenceDataApi.DictRows[apiReferenceList.Name]=MakeList(mySqlConnection,apiReferenceList);
				ActionOnList?.Invoke(apiReferenceList.Name,_fakeReferenceDataApi.DictRows[apiReferenceList.Name]);
			}
		}

		private JsonArray MakeList(MySqlConnection mySqlConnection,ApiReferenceList apiReferenceList) {
			string columnName=apiReferenceList.Name=="Prefs" || apiReferenceList.Name==ListsInMemory.PREFS_OF_JOBS ? nameof(Pref.PrefName) : apiReferenceList.Name==nameof(ForkSettings) ? nameof(ForkSetting.SettingKey)
				: apiReferenceList.Name==nameof(ClinicPrefs) ? nameof(ClinicPref.PrefName) : "";
			string Quote(IEnumerable<string> names) => string.Join(",",names.Select(x => "'"+x+"'"));
			string where=" WHERE TRUE";
			if(columnName!="" && apiReferenceList.RowsLeftOut.Count>0) {
				where+=" AND "+columnName+" NOT IN ("+Quote(apiReferenceList.RowsLeftOut)+")";
			}
			if(columnName!="" && apiReferenceList.OnlyRows.Count>0) {
				where+=" AND "+columnName+" IN ("+Quote(apiReferenceList.OnlyRows)+")";
			}
			if(apiReferenceList.Name=="Prefs") {
				where+=" AND "+columnName+" NOT IN ("+Quote(ApiReferenceLists.Get(ListsInMemory.PREFS_OF_JOBS).OnlyRows)+")";
			}
			if(apiReferenceList.Name==nameof(Clearinghouses)) {
				where+=" AND ClinicNum=0";//the clinics' own rows are asked for when a window needs them
			}
			if(apiReferenceList.Name==nameof(ProcMultiVisits)) {
				where+=" AND IsInProcess=1";
			}
			if(apiReferenceList.Name==nameof(UserOdPrefs)) {
				where+=" AND UserNum="+_userNum;
			}
			if(apiReferenceList.Name==nameof(Lans) && ListReads.IsEnglish(GetRows<Pref>(mySqlConnection,"SELECT * FROM preference WHERE PrefName='LanguageAndRegion'").Select(x => x.ValueString).FirstOrDefault()??"")) {
				where+=" AND FALSE";
			}
			if(apiReferenceList.Name==nameof(GroupPermissions) && !HasRight(mySqlConnection,nameof(EnumPermType.SecurityAdmin))) {
				where+=" AND UserGroupNum IN (SELECT UserGroupNum FROM usergroupattach WHERE UserNum="+_userNum+")";
			}
			string key=GetTable(mySqlConnection,"SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+apiReferenceList.Table.TableName+"' AND COLUMN_KEY='PRI'").Rows[0][0].ToString()!;
			string order=string.Join(",",apiReferenceList.Order.Where(x => x!="GroupPermKey").Append(key));
			List<TableBase> listRows=GetRows(mySqlConnection,apiReferenceList.Table.TypeRow,"SELECT * FROM "+apiReferenceList.Table.TableName+where+" ORDER BY "+order);
			if(apiReferenceList.Name==nameof(GroupPermissions)) {//the fork's own are in a table of theirs
				listRows.AddRange(GetRows<ForkGroupPermission>(mySqlConnection,"SELECT * FROM forkgrouppermission"+where+" ORDER BY ForkGroupPermNum").Select(x => x.ToGroupPermission()));
			}
			foreach(Pref pref in listRows.OfType<Pref>().Where(x => x.PrefName==nameof(PrefName.DistributorKey))) {
				pref.ValueString=ListReads.ToYesNo(pref.ValueString);
				pref.Comments="";
			}
			JsonArray jsonArray=new JsonArray();
			foreach(TableBase row in listRows) {
				JsonObject jsonObject=ApiRowValues.ToJson(apiReferenceList.Table,row);
				if(row is ProgramProperty programProperty && (programProperty.IsMasked || ListReads.IsCredential(programProperty.PropertyDesc,programProperty.IsHighSecurity))) {
					jsonObject[nameof(ProgramProperty.IsMasked)]=true;
					jsonObject.Remove(nameof(ProgramProperty.PropertyValue));
				}
				jsonArray.Add((JsonNode?)jsonObject);
			}
			return jsonArray;
		}
		#endregion Rows

		#region The schedule
		private static JsonObject MakeCovers() {
			return new JsonObject { ["PatNums"]=new JsonArray() };
		}

		private bool IsLimited(MySqlConnection mySqlConnection) {
			return GetNums(mySqlConnection,"SELECT ClinicIsRestricted FROM userod WHERE UserNum="+_userNum)[0]!=0;
		}

		private string GetClinics() {
			return "(SELECT ClinicNum FROM userclinic WHERE UserNum="+_userNum+" UNION SELECT ClinicNum FROM userod WHERE UserNum="+_userNum+")";
		}

		private static string Join(IEnumerable<long> nums) {
			return string.Join(",",nums.DefaultIfEmpty(0));
		}

		private static List<long> GetList(Dictionary<string,string> dictQuery,string name) {
			return dictQuery.TryGetValue(name,out string? values) ? values.Split(',').Select(x => long.Parse(x,CultureInfo.InvariantCulture)).ToList() : new List<long>();
		}

		private static JsonArray ToArray(IEnumerable<JsonObject> rows) {
			return new JsonArray(rows.Select(x => (JsonNode?)x).ToArray());
		}

		private static string ToDate(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static JsonNode? ToKey(long key) {
			return key==0 ? null : JsonValue.Create(key);
		}

		///<summary>Only for plain appointments: without procedures, insurance, laboratory cases or recalls, which the tests of S2 have (tests/FB2Tests).</summary>
		private JsonObject MakePeriod(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			string from=dictQuery["DateFrom"];
			string to=dictQuery["DateTo"];
			HashSet<string> hashSetParts=dictQuery["Parts"].Split(',').ToHashSet(StringComparer.Ordinal);
			List<long> listOpNums=GetList(dictQuery,"OperatoryNums");
			List<long> listProvNums=GetList(dictQuery,"ProvNums");
			if(dictQuery.TryGetValue("ApptViewNum",out string? apptViewNum)) {
				string clinic=dictQuery.TryGetValue("ClinicNum",out string? clinicNum) ? " AND ClinicNum="+long.Parse(clinicNum,CultureInfo.InvariantCulture) : "";
				long.Parse(apptViewNum,CultureInfo.InvariantCulture);
				listOpNums.AddRange(GetNums(mySqlConnection,apptViewNum=="0" ? "SELECT OperatoryNum FROM operatory WHERE IsHidden=0"+clinic : "SELECT OpNum FROM apptviewitem WHERE OpNum>0 AND ApptViewNum="+apptViewNum));
				listProvNums.AddRange(GetNums(mySqlConnection,apptViewNum=="0" ? "SELECT ProvDentist FROM operatory WHERE IsHidden=0 AND ProvDentist>0"+clinic+" UNION SELECT ProvHygienist FROM operatory WHERE IsHidden=0 "
					+"AND ProvHygienist>0"+clinic : "SELECT ProvNum FROM apptviewitem WHERE ProvNum>0 AND ApptViewNum="+apptViewNum));
			}
			JsonObject jsonObject=new JsonObject { ["DateFrom"]=from,["DateTo"]=to,["Covers"]=MakeCovers() };
			if(hashSetParts.Contains("Appointments")) {
				string providers=listProvNums.Count==0 ? "" : " OR ProvNum IN ("+Join(listProvNums)+") OR ProvHyg IN ("+Join(listProvNums)+")";
				List<Appointment> listAppointments=GetRows<Appointment>(mySqlConnection,"SELECT * FROM appointment WHERE (AptDateTime>='"+from+"' AND AptDateTime<'"+to+"'+INTERVAL 1 DAY AND AptStatus IN (1,2,5,7,8) AND "
					+(listOpNums.Count==0 ? "FALSE" : "(Op IN ("+Join(listOpNums)+")"+providers+")")+") OR AptNum IN ("+Join(GetList(dictQuery,"PinnedAptNums"))+") ORDER BY AptNum");
				jsonObject["Appointments"]=ToArray(listAppointments.Select(x => MakeAppointment(mySqlConnection,x)));
				jsonObject["Patients"]=ToArray(listAppointments.Select(x => x.PatNum).Distinct().Select(x => MakePatient(mySqlConnection,x)));
			}
			bool isLimited=IsLimited(mySqlConnection);
			if(hashSetParts.Contains("Schedules")) {
				List<Schedule> listSchedules=GetRows<Schedule>(mySqlConnection,"SELECT * FROM schedule WHERE SchedDate BETWEEN '"+from+"' AND '"+to+"'"+(listOpNums.Count==0 ? "" : " AND (NOT EXISTS(SELECT * FROM scheduleop "
					+"WHERE scheduleop.ScheduleNum=schedule.ScheduleNum) OR EXISTS(SELECT * FROM scheduleop WHERE scheduleop.ScheduleNum=schedule.ScheduleNum AND OperatoryNum IN ("+Join(listOpNums)+")))")
					+(isLimited ? " AND (SchedType<>"+(int)ScheduleType.Practice+" OR ClinicNum=0 OR ClinicNum IN "+GetClinics()+") AND (SchedType<>"+(int)ScheduleType.Employee+" OR "+GetEmployeesOf(GetClinics())+")" : "")
					+" ORDER BY StartTime,ScheduleNum");
				jsonObject["Schedules"]=ToArray(listSchedules.Select(x => {
					JsonObject jsonObjectSchedule=ApiRowValues.ToJson(ApiRowTables.Get<Schedule>(),x);
					jsonObjectSchedule["ETag"]="\"s"+x.ScheduleNum+"\"";
					jsonObjectSchedule["OperatoryNums"]=new JsonArray(GetNums(mySqlConnection,"SELECT OperatoryNum FROM scheduleop WHERE ScheduleNum="+x.ScheduleNum+" ORDER BY ScheduleOpNum").Select(y => (JsonNode?)y).ToArray());
					return jsonObjectSchedule;
				}));
			}
			foreach((string part,ScheduleType scheduleType) in new[] { ("Employees",ScheduleType.Employee),("Providers",ScheduleType.Provider) }.Where(x => hashSetParts.Contains(x.Item1))) {
				jsonObject[part]=ToArray(GetRows<Schedule>(mySqlConnection,"SELECT * FROM schedule WHERE SchedType="+(int)scheduleType+" AND StopTime>0 AND SchedDate BETWEEN '"+from+"' AND '"+to+"'"
					+(isLimited && scheduleType==ScheduleType.Employee ? " AND "+GetEmployeesOf(GetClinics()) : "")+" ORDER BY StartTime,ScheduleNum")
					.Select(x => new JsonObject { ["ScheduleNum"]=x.ScheduleNum,["ProvNum"]=ToKey(x.ProvNum),["EmployeeNum"]=ToKey(x.EmployeeNum),["SchedDate"]=ToDate(x.SchedDate),
						["StartTime"]=x.StartTime.ToString("hh\\:mm\\:ss",CultureInfo.InvariantCulture),["StopTime"]=x.StopTime.ToString("hh\\:mm\\:ss",CultureInfo.InvariantCulture),["Note"]=x.Note }));
			}
			if(hashSetParts.Contains("LabCases")) {
				jsonObject["LabCases"]=new JsonArray();
			}
			if(hashSetParts.Contains("ProductionGoal")) {
				jsonObject["ProductionGoal"]=0;
			}
			if(hashSetParts.Contains("WaitingRoom")) {
				jsonObject["WaitingRoom"]=GetWaiting(mySqlConnection);
			}
			return jsonObject;
		}

		///<summary>As Employees.GetEmpsForClinic: somebody without a user belongs to no clinic.</summary>
		private static string GetEmployeesOf(string clinics) {
			return "EmployeeNum IN (SELECT userod.EmployeeNum FROM userod LEFT JOIN userclinic ON userclinic.UserNum=userod.UserNum WHERE userod.ClinicNum>0 AND (userclinic.ClinicNum IS NULL OR userclinic.ClinicNum IN "+clinics+"))";
		}

		private static JsonObject MakeAppointment(MySqlConnection mySqlConnection,Appointment appointment) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
			using DataTable table=GetTable(mySqlConnection,"SELECT FieldName,FieldValue FROM apptfield WHERE AptNum="+appointment.AptNum+" ORDER BY ApptFieldNum");
			AppointmentInPeriod appointmentInPeriod=new AppointmentInPeriod { ETag="\"a"+appointment.AptNum+"\"",ApptFields=ToFields(table) };
			return Complete(jsonObject,appointmentInPeriod);
		}

		private static List<AppointmentPeriodField> ToFields(DataTable table) {
			return table.Rows.Cast<DataRow>().Select(x => new AppointmentPeriodField { FieldName=x[0].ToString()!,FieldValue=x[1].ToString()! }).ToList();
		}

		private static JsonObject Complete(JsonObject jsonObject,object value) {
			JsonSerializerOptions jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never };
			foreach(KeyValuePair<string,JsonNode?> member in JsonSerializer.SerializeToNode(value,value.GetType(),jsonSerializerOptions)!.AsObject().Where(x => !jsonObject.ContainsKey(x.Key)).ToList()) {
				jsonObject[member.Key]=member.Value?.DeepClone();
			}
			return jsonObject;
		}

		private static JsonObject MakePatient(MySqlConnection mySqlConnection,long patNum) {
			Patient patient=GetRows<Patient>(mySqlConnection,"SELECT * FROM patient WHERE PatNum="+patNum).Single();
			Patient guarantor=GetRows<Patient>(mySqlConnection,"SELECT * FROM patient WHERE PatNum="+patient.Guarantor).Single();
			bool hasBirthdate=patient.Birthdate.Year>1880;
			int months=(DateTime.Today.Year-patient.Birthdate.Year)*12+DateTime.Today.Month-patient.Birthdate.Month-(DateTime.Today.Day<patient.Birthdate.Day ? 1 : 0);
			using DataTable table=GetTable(mySqlConnection,"SELECT FieldName,FieldValue FROM patfield WHERE PatNum="+patNum+" ORDER BY PatFieldNum");
			return Complete(new JsonObject(),new AppointmentPeriodPatient {
				PatNum=patient.PatNum,Guarantor=patient.Guarantor,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,Address=patient.Address,Address2=patient.Address2,
				City=patient.City,State=patient.State,Zip=patient.Zip,AddrNote=patient.AddrNote,HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,Email=patient.Email,
				AgeYears=hasBirthdate ? months/12 : (int?)null,AgeMonths=hasBirthdate ? months%12 : (int?)null,PreferConfirmMethod=patient.PreferConfirmMethod.ToString(),
				PreferContactMethod=patient.PreferContactMethod.ToString(),PreferRecallMethod=patient.PreferRecallMethod.ToString(),AskToArriveEarly=patient.AskToArriveEarly,Language=patient.Language,Ward=patient.Ward,
				BillingType=patient.BillingType==0 ? (long?)null : patient.BillingType,CreditType=patient.CreditType,ImageFolder=patient.ImageFolder,ApptModNote=patient.ApptModNote,MedUrgNote=patient.MedUrgNote,
				Premed=patient.Premed,HasMedicalAlert=patient.Premed || patient.MedUrgNote!="",FamFinUrgNote=guarantor.FamFinUrgNote,HasFamilyBalance=guarantor.BalTotal>0,PatFields=ToFields(table),
				Birthdate=GetNums(mySqlConnection,"SELECT COUNT(*) FROM apptviewitem WHERE ElementDesc='Birthdate'")[0]>0 && hasBirthdate ? DateOnly.FromDateTime(patient.Birthdate) : (DateOnly?)null,
			});
		}

		private JsonArray GetWaiting(MySqlConnection mySqlConnection) {
			using DataTable table=GetTable(mySqlConnection,"SELECT appointment.AptNum,appointment.PatNum,LName,FName,Preferred,Op,AptDateTime,DateTimeArrived FROM appointment INNER JOIN patient ON patient.PatNum=appointment.PatNum "
				+"WHERE DATE(AptDateTime)=CURDATE() AND DateTimeArrived>CURDATE() AND DATE(DateTimeArrived)=CURDATE() AND TIME(DateTimeSeated)=0 AND TIME(DateTimeDismissed)=0 AND AptStatus IN (1,2) "
				+(IsLimited(mySqlConnection) ? "AND Op IN (SELECT OperatoryNum FROM operatory WHERE ClinicNum IN "+GetClinics()+") " : "")+"ORDER BY AptDateTime");
			string ToText(object value) => PracticeClock.ToApi((DateTime)value)!.Value.ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture);
			return ToArray(table.Rows.Cast<DataRow>().Select(x => new JsonObject { ["AptNum"]=Convert.ToInt64(x["AptNum"],CultureInfo.InvariantCulture),["PatNum"]=Convert.ToInt64(x["PatNum"],CultureInfo.InvariantCulture),
				["LName"]=x["LName"].ToString(),["FName"]=x["FName"].ToString(),["Preferred"]=x["Preferred"].ToString(),["Op"]=ToKey(Convert.ToInt64(x["Op"],CultureInfo.InvariantCulture)),
				["AptDateTime"]=ToText(x["AptDateTime"]),["DateTimeArrived"]=ToText(x["DateTimeArrived"]) }));
		}
		#endregion The schedule
	}
}
