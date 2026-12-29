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
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;

namespace ApiTrialTests.Reads {
	///<summary>A secret without its value.</summary>
	public sealed class SecretRead {
		public string Name { get; set; }="";
		public bool IsThere { get; set; }
		public bool IsAsStored { get; set; }
	}

	public static class ProgramLinkReads {
		private const int COUNT=3;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Program link credentials, for one start of the other program") { Operations=new[] { ApiOperations.ShowProgramLinkCredentials },
				Writes=new[] { EnumPermType.Setup },IsLineEachTime=true,Cases=GetLinks };
			yield return new ReadTrial("X-Charge's saved cards, the list of the check") { Covers=new[] { "XChargeTokenCheck.GetCards" },Operations=new[] { ApiOperations.ListCreditCardsStoredAtXCharge },
				Rights=new[] { EnumPermType.Setup },Cases=x => new[] { new ReadCase("all",() => XChargeTokenCheck.GetCards().Select(WithoutToken).ToList()) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]=nameof(XChargeCheckCard.CreditCardNum) } } } } };
			yield return new ReadTrial("X-Charge's saved cards, the token of one") { Covers=new[] { "XChargeTokenCheck.GetToken" },Operations=new[] { ApiOperations.ShowCreditCardXChargeToken },
				Rights=new[] { EnumPermType.Setup },Writes=new[] { EnumPermType.Setup },IsLineEachTime=true,Cases=GetTokens };
			//What the setup window shows: the server's answer, or this computer's own while the server doesn't make these calls.
			yield return new ReadTrial("QuickBooks Online, the state of the connection") { Covers=new[] { "QuickBooksOnlineCalls.GetConnection" },Operations=new[] { ApiOperations.GetQuickBooksOnline },
				Cases=x => new[] { new ReadCase("practice",() => new[] { MakeState(null) },() => new[] { MakeState(QuickBooksOnlineCalls.GetConnection()) }) } };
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
