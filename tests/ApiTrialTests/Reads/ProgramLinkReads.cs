// READS-L1: what the program asks for one call that this computer makes itself (docs/port-notes/READS-L1.md, "Credentials of program links"): the credentials of a program link, and the token of a card that
// X-Charge holds. A result says whether each is there and whether it is the stored one, never what it is: results and differences are written into files.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.PostcardMania;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;

namespace ApiTrialTests.Reads {
	///<summary>A secret without its value.</summary>
	public sealed class SecretRead {
		public string Name { get; set; }="";
		public bool IsThere { get; set; }
		public bool IsAsStored { get; set; }
	}

	///<summary>What the Postcards window shows of a clinic's account.</summary>
	public sealed class PostcardsRead {
		public string Name { get; set; }="Postcards";
		public bool IsConfigured { get; set; }
		public string Environment { get; set; }="";
		public bool IsAgreementOnFile { get; set; }
		public string DefaultMailClass { get; set; }="";
		public string ReturnAddress { get; set; }="";
	}

	public static class ProgramLinkReads {
		private const int COUNT=3;

		///<summary>As the file has them, all texts, in one order: the program's query has none.</summary>
		private static System.Data.DataTable ShowCalls(System.Data.DataTable table) {
			System.Data.DataTable tableShown=new System.Data.DataTable(ReadResult.NAME);
			table.Columns.Cast<System.Data.DataColumn>().ToList().ForEach(x => tableShown.Columns.Add(x.ColumnName,typeof(string)));
			foreach(string[] row in table.Rows.Cast<System.Data.DataRow>().Select(x => x.ItemArray.Select(y => y is DateTime dateTime ? dateTime.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture) : y?.ToString()??"").ToArray())
				.OrderBy(x => string.Join("|",x),StringComparer.Ordinal))
			{
				tableShown.Rows.Add(row.ToArray<object>());
			}
			return tableShown;
		}

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Program link credentials, for one start of the other program") { Operations=new[] { ApiOperations.ShowProgramLinkCredentials },
				Writes=new[] { EnumPermType.Setup },IsLineEachTime=true,Cases=GetLinks };
			yield return new ReadTrial("Program links, the patient that one sends") { Covers=new[] { "BridgeReads.IsOn" },Operations=new[] { ApiRowTables.Get<Patient>().Get! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView },Cases=GetPatientsSent };
			yield return new ReadTrial("Program links, what is sent beside the patient") { Operations=new[] { ApiRowTables.Get<RefAttach>().List!,ApiRowTables.Get<PatPlan>().List!,ApiRowTables.Get<InsSub>().Get!,
				ApiRowTables.Get<InsPlan>().Get! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule },Cases=x =>
				x.GetNums("SELECT PatNum FROM refattach WHERE RefType=1 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT)
					.Concat(x.GetNums("SELECT PatNum FROM patplan GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT)).Distinct().Select(patNum =>
						new ReadCase("PatNum "+patNum,() => {
							(InsSub? insSub,InsPlan? insPlan)=BridgeReads.GetPrimaryInsurance(patNum);
							return new[] { new { Name="Beside",ReferralNum=Referrals.GetReferralForPat(patNum,BridgeReads.GetRefAttaches(patNum))?.ReferralNum??0,
								Doctors=string.Join(",",Referrals.GetIsDoctorReferralsForPat(patNum,BridgeReads.GetRefAttaches(patNum)).Select(y => y.ReferralNum)),
								Subscriber=insSub?.Subscriber??0,GroupName=insPlan?.GroupName??"",GroupNum=insPlan?.GroupNum??"",CarrierNum=insPlan?.CarrierNum??0,EmployerNum=insPlan?.EmployerNum??0 } };
						})) };
			//Not for a user who is limited to clinics: the API refuses, as the file is the whole practice's (READS-LINKS.md).
			yield return new ReadTrial("DemandForce, its file") { Operations=new[] { ApiOperations.ListPatientsForDemandForce },Cases=x => x.User.ClinicIsRestricted || !Programs.IsEnabled(ProgramName.DemandForce)
				? Array.Empty<ReadCase>() : new[] { new ReadCase("the whole practice",() => DemandForceExport.MakeFile("","",new DateTime(2026,9,1),y => { }).Split("\r\n").Select((y,i) => new { Name="Lines",Line=i,Text=y }).ToArray()) } };
			yield return new ReadTrial("Trophy, the folders that patients have") { Operations=new[] { ApiOperations.ListTrophyFoldersInUse },Cases=x => new[] { new ReadCase("three",() =>
				BridgeReads.GetTrophyFoldersInUse(new[] { "S0000001","S_000001","S%" }).OrderBy(y => y).Select(y => new { Name="Folder",Folder=y }).ToArray()) } };
			//Not for a user who is limited to clinics: the API gives the appointments of theirs (READS-LINKS.md).
			yield return new ReadTrial("HouseCalls, the appointments of its file") { Operations=new[] { ApiRowTables.Get<Appointment>().List!,ApiRowTables.Get<Patient>().List! },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Cases=x => x.User.ClinicIsRestricted
				? Array.Empty<ReadCase>() : x.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE AptStatus=1 GROUP BY DATE(AptDateTime) ORDER BY COUNT(*) DESC,DATE(AptDateTime) LIMIT "+COUNT).Select(date =>
					new ReadCase(date.ToString("yyyy-MM-dd"),() => ShowCalls(HouseCallsQueries.GetHouseCalls(date,date.AddDays(1)))) {
						Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
			yield return new ReadTrial("X-Charge's saved cards, the list of the check") { Covers=new[] { "XChargeTokenCheck.GetCards" },Operations=new[] { ApiOperations.ListCreditCardsStoredAtXCharge },
				Rights=new[] { EnumPermType.Setup },Cases=x => new[] { new ReadCase("all",() => XChargeTokenCheck.GetCards().Select(WithoutToken).ToList()) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]=nameof(XChargeCheckCard.CreditCardNum) } } } } };
			yield return new ReadTrial("X-Charge's saved cards, those that a patient still has") { Covers=new[] { "XChargeTokenCheck.GetNumsOfPatient" },Operations=new[] { ApiOperations.ListCreditCards },
				Rights=new[] { EnumPermType.AccountModule },Cases=x => x.GetNums("SELECT PatNum FROM creditcard WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+COUNT).Select(patNum =>
					new ReadCase("PatNum "+patNum,() => XChargeTokenCheck.GetNumsOfPatient(patNum).OrderBy(y => y).Select(y => new { Name="Card",CreditCardNum=y }).ToArray())) };
			yield return new ReadTrial("X-Charge's saved cards, the token of one") { Covers=new[] { "XChargeTokenCheck.GetToken" },Operations=new[] { ApiOperations.ShowCreditCardXChargeToken },
				Rights=new[] { EnumPermType.Setup },Writes=new[] { EnumPermType.Setup },IsLineEachTime=true,Cases=GetTokens };
			//What the setup window shows: the server's answer, or this computer's own while the server doesn't make these calls.
			yield return new ReadTrial("QuickBooks Online, the state of the connection") { Covers=new[] { "QuickBooksOnlineCalls.GetConnection" },Operations=new[] { ApiOperations.GetQuickBooksOnline },
				Cases=x => new[] { new ReadCase("practice",() => new[] { MakeState(null) },() => new[] { MakeState(QuickBooksOnlineCalls.GetConnection()) }) } };
			yield return new ReadTrial("Postcards, the state of a clinic's account") { Covers=new[] { "PostcardCalls.GetState" },Operations=new[] { ApiOperations.GetPostcards },
				Rights=new[] { EnumPermType.Advertising },Cases=x => new long[] { 0 }.Concat(x.GetClinicNums()).Distinct().Take(COUNT)
					.Select(y => new ReadCase("clinic "+y,() => new[] { MakePostcards(y) },() => new[] { MakePostcards(PostcardCalls.GetState(y)) })) };
		}

		///<summary>As a link sends it, whatever the user may see: the Social Security number and the birth date of the database.</summary>
		private static IEnumerable<ReadCase> GetPatientsSent(ReadData readData) {
			OpenPmsDentalBusiness.Program? program=BridgeReads.ProgNamesPrivate.Select(x => Programs.GetFirstOrDefault(y => y.ProgName==x)).FirstOrDefault(x => x!=null && x.Enabled);
			if(program==null) {
				yield break;
			}
			foreach(long patNum in readData.GetNums("SELECT PatNum FROM patient WHERE SSN!='' AND PatStatus=0 ORDER BY PatNum LIMIT "+COUNT)) {
				yield return new ReadCase("PatNum "+patNum,() => MakeSent(Patients.GetPat(patNum)),() => MakeSent(BridgeReads.AskPatient(program,patNum,isOriginalOfClone:false)));
			}
		}

		private static object MakeSent(Patient? patient) {
			return new[] { new { Name="Patient",patient!.PatNum,patient.LName,patient.FName,patient.SSN,Birthdate=patient.Birthdate.ToString("yyyy-MM-dd"),patient.ChartNumber,patient.HmPhone,patient.Address } };
		}

		///<summary>As the window shows it from this computer's own reads.</summary>
		private static PostcardsRead MakePostcards(long clinicNum) {
			PostcardManiaAccount account=PostcardManiaProgram.GetAccount(clinicNum);
			return new PostcardsRead { IsConfigured=account.IsConfigured,Environment=account.IsConfigured ? account.Environment : "",IsAgreementOnFile=PostcardManiaProgram.IsBaaOnFile(),
				DefaultMailClass=PostcardManiaProgram.GetDefaultMailClass(),
				ReturnAddress=AdvertisingPostcards.DescribeReturnAddress(AdvertisingPostcards.BuildReturnAddress(clinicNum)).Replace("\r\n","\n") };
		}

		private static PostcardsRead MakePostcards(PostcardsState postcardsState) {
			return new PostcardsRead { IsConfigured=postcardsState.IsConfigured,Environment=postcardsState.IsConfigured ? postcardsState.Environment : "",IsAgreementOnFile=postcardsState.IsAgreementOnFile,
				DefaultMailClass=postcardsState.DefaultMailClass,ReturnAddress=(postcardsState.ReturnAddress??"").Replace("\r\n","\n") };
		}

		private static SecretRead MakeState(QuickBooksOnlineConnection? quickBooksOnlineConnection) {
			bool isConnected=quickBooksOnlineConnection==null ? OpenPmsDentalBusiness.Qbo.QboSettings.Load().IsConnected : quickBooksOnlineConnection.State==QuickBooksOnlineCalls.StateConnected;
			return new SecretRead { Name="QuickBooks Online",IsThere=isConnected,IsAsStored=true };
		}

		private static SecretRead Make(string name,string? value,string stored) {
			return new SecretRead { Name=name,IsThere=!string.IsNullOrEmpty(value),IsAsStored=(value??"")==stored };
		}

		///<summary>The links that need no card, those of them that are switched on.</summary>
		private static IEnumerable<ReadCase> GetLinks(ReadData readData) {
			long clinicNum=readData.GetClinicNums().First();
			foreach((ProgramName programName,string propertyDesc) in new[] { (ProgramName.PreXionViewer,"Password"),(ProgramName.DentalStudio,"UserPassword"),(ProgramName.Clerri,ClerriProgram.PropClientKey) }) {
				OpenPmsDentalBusiness.Program? program=Programs.GetCur(programName);
				if(program==null || !program.Enabled || (programName==ProgramName.Clerri && !ClerriProgram.ContainsTag(ProgramProperties.GetValOrDefault(program.ProgramNum,ClerriProgram.PropDashboardAddress,0),
					ClerriProgram.TagClientKey)))
				{
					continue;
				}
				string stored=programName==ProgramName.Clerri ? ClerriProgram.ReadClientKey(program.ProgramNum,clinicNum).PlainText
					: CodeBase.Secrets.TryDecrypt(ProgramProperties.GetPropVal(program.ProgramNum,propertyDesc))??"";
				yield return new ReadCase(programName+", clinic "+clinicNum,() => {
					SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Program link credentials read: "+programName+", for "+(clinicNum==0 ? "the practice" : Clinics.GetDesc(clinicNum))+".");
					return new[] { Make(propertyDesc,stored,stored) };
				},() => {
					ProgramLinkCredentials programLinkCredentials=ProgramLinkCredentialCalls.Show(program.ProgramNum,clinicNum);
					return new[] { Make(propertyDesc,programName==ProgramName.Clerri ? programLinkCredentials.ClientKey : programLinkCredentials.Password,stored) };
				});
			}
		}

		private static XChargeCheckCard WithoutToken(XChargeCheckCard xChargeCheckCard) {
			xChargeCheckCard.Token=null;
			return xChargeCheckCard;
		}

		private static IEnumerable<ReadCase> GetTokens(ReadData readData) {
			foreach(XChargeCheckCard xChargeCheckCard in XChargeTokenCheck.GetCards().GroupBy(x => x.Token=="").SelectMany(x => x.Take(COUNT))) {
				string stored=xChargeCheckCard.Token!;
				yield return new ReadCase("CreditCardNum "+xChargeCheckCard.CreditCardNum,() => {
					if(stored!="") {
						SecurityLogs.MakeLogEntry(EnumPermType.Setup,xChargeCheckCard.PatNum,"X-Charge token shown: "+xChargeCheckCard.CCNumberMasked+".");
					}
					return new[] { Make("Token",stored,stored) };
				},() => new[] { Make("Token",XChargeTokenCheck.GetToken(new XChargeCheckCard { CreditCardNum=xChargeCheckCard.CreditCardNum }),stored) });
			}
		}
	}
}
