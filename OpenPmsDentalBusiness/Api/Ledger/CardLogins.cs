// READS-PAYMENTS, piece P11 (docs/port-notes/READS-PAYMENTS.md): the login of a card company for the one card transaction that this computer sends itself: to X-Charge's program, to the terminal of Global
// Payments V1, or to PaySimple with a number that staff typed. When the settings came through the OpenPMS API they don't have it: it is asked for just after the start, for this transaction alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CardLogins {
		///<summary>In the place of X-Charge's password in what is made ready before the start. Never sent: Fill puts the password there.</summary>
		private const string PASSWORD_LATER="PASSWORD-COMES-WITH-THE-START";
		private const string XCHARGE_PASSWORD="Password";
		private static readonly AsyncLocal<CardRun?> _cardRunInUse=new AsyncLocal<CardRun?>();

		///<summary>Whether the settings of the program links come through the OpenPMS API, and so without the logins of the card companies. A company's web service is then asked by the server alone: the
		///program's own calls of X-Web and of Global Payments V1's page have no login, and no table for their answers. X-Charge's program, the terminal of Global Payments V1 and a number typed for PaySimple
		///stay this computer's (GetLinkToAsk).</summary>
		public static bool AreLeftOut() {
			return ApiLists.IsOn();
		}

		///<summary>Whether nobody can send this transaction: the API left it to this computer, which has no login for that company. The practice has not switched the company over (CardCompanyCheck).</summary>
		public static bool IsWithoutSender(CardRun cardRun) {
			return AreLeftOut() && !cardRun.IsByServer && cardRun.Start.Source.In(CreditCardSource.EdgeExpressCNP,CreditCardSource.XWeb);
		}

		///<summary>The program link whose login has to be asked for before this transaction is sent; null when the server sends it, when the settings here have the login, or when it needs none.</summary>
		public static Program? GetLinkToAsk(CardRun cardRun) {
			if(cardRun.IsByServer) {
				return null;
			}
			long clinicNum=cardRun.Start.ClinicNum;
			switch(cardRun.Start.Source) {
				case CreditCardSource.XServer:
					Program? programXCharge=Programs.GetCur(ProgramName.Xcharge);
					return programXCharge!=null && ProgramLinkCredentialCalls.IsNotTold(programXCharge.ProgramNum,XCHARGE_PASSWORD,clinicNum) ? programXCharge : null;
				case CreditCardSource.EdgeExpressRCM:
					Program? programEdgeExpress=Programs.GetCur(ProgramName.EdgeExpress);
					return programEdgeExpress!=null && ProgramLinkCredentialCalls.IsNotTold(programEdgeExpress.ProgramNum,ProgramProperties.PropertyDescs.EdgeExpress.AuthKey,clinicNum) ? programEdgeExpress : null;
				case CreditCardSource.PaySimple:
				case CreditCardSource.PaySimpleACH:
					Program? programPaySimple=Programs.GetCur(ProgramName.PaySimple);
					return programPaySimple!=null && VendorCredentials.ReadSecret(programPaySimple.ProgramNum,PaySimple.PropertyDescs.PaySimpleApiKey,clinicNum,LegacyPolicy.AcceptPlaintext).Status==SecretReadStatus.NotTold
						? programPaySimple : null;
				default:
					return null;
			}
		}

		///<summary>For the call to the card company, and no longer: until it is disposed, what this thread asks the company goes with the login of the transaction. Null: the login is in the settings.</summary>
		public static IDisposable? Use(CardRun? cardRun) {
			if(cardRun?.Login==null) {
				return null;
			}
			CardRun? cardRunBefore=_cardRunInUse.Value;
			_cardRunInUse.Value=cardRun;
			return new Scope(cardRunBefore);
		}

		///<summary>The login in use for this link; null when the settings have it.</summary>
		internal static ProgramLinkCredentials? GetInUse(ProgramName programName) {
			ProgramLinkCredentials? programLinkCredentials=_cardRunInUse.Value?.Login;
			return programLinkCredentials?.ProgName==programName.ToString() ? programLinkCredentials : null;
		}

		///<summary>For the command line of X-Charge, made ready before the start: the password, or what Fill puts it for.</summary>
		public static string GetXChargePassword(long programNum,long clinicNum) {
			return LedgerCalls.IsOn() && ProgramLinkCredentialCalls.IsNotTold(programNum,XCHARGE_PASSWORD,clinicNum) ? PASSWORD_LATER
				: MiscUtils.Decrypt(ProgramProperties.GetPropVal(programNum,XCHARGE_PASSWORD,clinicNum));
		}

		///<summary>Just after the start: the command line with the password.</summary>
		public static string Fill(string arguments,CardRun? cardRun) {
			return arguments.Replace(PASSWORD_LATER,cardRun?.Login?.Password??"",StringComparison.Ordinal);
		}

		private sealed class Scope:IDisposable {
			private readonly CardRun? _cardRunBefore;

			public Scope(CardRun? cardRunBefore) {
				_cardRunBefore=cardRunBefore;
			}

			public void Dispose() {
				_cardRunInUse.Value=_cardRunBefore;
			}
		}
	}
}
