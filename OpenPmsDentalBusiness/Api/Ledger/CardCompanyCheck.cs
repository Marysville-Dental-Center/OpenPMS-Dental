// READS-PAYMENTS, piece P11 (docs/port-notes/READS-PAYMENTS.md; the conditions: docs/port-notes/READS-L1.md, "The rule for switching on"): once the settings of the program links come through the OpenPMS
// API, no computer has the logins of the card companies any more. So every call to them that isn't this computer's own has to be the server's: its version has to have them, and the practice has to have
// switched each company that it uses over to it. Both are asked before, and not found out at the first sale.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CardCompanyCheck {
		private const string PATH_CARDS="/creditcards";
		private const string CALLS=CardServerCalls.Feature;
		private const string WAITS=CardWait.Feature;
		private const string SIGNED="SignedByServer";
		private const string REMOVED="RemovedAtProcessor";
		private const string CHANGED="ChangedAtProcessor";

		///<summary>The companies whose calls are the server's, with what the program needs of the server for each. X-Charge has none: its program on this computer gets its login for each start.</summary>
		private static readonly (CardCompany cardCompany,CreditCardSource creditCardSource,string[] arrayFeatures)[] _arrayNeeds=new[] {
			(CardCompany.GlobalPaymentsV1,CreditCardSource.EdgeExpressCNP,new[] { CALLS,WAITS,REMOVED,CHANGED }),
			(CardCompany.GlobalPaymentsV2,CreditCardSource.MeetInTheCloudTerminal,new[] { CALLS,WAITS }),
			(CardCompany.PayConnect,CreditCardSource.PayConnect,new[] { CALLS,WAITS,SIGNED }),
			(CardCompany.PaySimple,CreditCardSource.PaySimple,new[] { CALLS,REMOVED }),
			(CardCompany.XWeb,CreditCardSource.XWeb,new[] { CALLS,REMOVED,CHANGED }),
		};

		#region The server's version
		///<summary>What a server has to have, whatever the practice uses, before the lists with the program links' settings are read through it (ApiRouting.IsReadRouted).</summary>
		public static IReadOnlyList<(string path,string feature)> FeaturesOfLists { get; }=_arrayNeeds.SelectMany(x => x.arrayFeatures).Distinct().Select(x => (GetPath(x),x)).ToList();

		private static string GetPath(string feature) {
			return feature==REMOVED || feature==CHANGED ? PATH_CARDS : CardServerCalls.ResourcePath;
		}

		///<summary>What the server's version doesn't have for a company; empty when it can make all its calls.</summary>
		public static List<string> GetFeaturesMissing(SystemCapabilities systemCapabilities,CardCompany cardCompany) {
			return _arrayNeeds.Where(x => x.cardCompany==cardCompany).SelectMany(x => x.arrayFeatures).Where(x => !ApiRouting.IsFeatureServed(systemCapabilities,GetPath(x),x)).ToList();
		}
		#endregion The server's version

		#region The practice
		///<summary>The server lists this for a company while the practice has it switched over: then the server makes the company's calls (RunBy Server). By the name of the source, as in a card transaction.</summary>
		public static string GetFeatureSwitchedOver(CardCompany cardCompany) {
			return CALLS+"."+_arrayNeeds.First(x => x.cardCompany==cardCompany).creditCardSource;
		}

		///<summary>The companies whose calls are the server's and that this practice uses, by the program links in memory.</summary>
		public static List<CardCompany> GetInUse() {
			List<CardCompany> listCardCompanies=new List<CardCompany>();
			void AddIf(bool isInUse,CardCompany cardCompany) {
				if(isInUse) {
					listCardCompanies.Add(cardCompany);
				}
			}
			AddIf(Programs.IsEnabled(ProgramName.EdgeExpress),CardCompany.GlobalPaymentsV1);
			AddIf(Programs.IsEnabled(ProgramName.MeetInTheCloud),CardCompany.GlobalPaymentsV2);
			AddIf(Programs.IsEnabled(ProgramName.PayConnect),CardCompany.PayConnect);
			AddIf(Programs.IsEnabled(ProgramName.PaySimple),CardCompany.PaySimple);
			Program? programXCharge=Programs.GetCur(ProgramName.Xcharge);//X-Web is set up in its link
			AddIf(programXCharge?.Enabled==true && ProgramProperties.GetWhere(x => x.ProgramNum==programXCharge.ProgramNum && x.PropertyDesc=="XWebID").Exists(x => !x.IsValueTold()
				|| !string.IsNullOrWhiteSpace(x.PropertyValue)),CardCompany.XWeb);
			return listCardCompanies;
		}

		///<summary>Why this practice's card payments would stop with the program links' settings read through the API, in words for staff; "" when they would not. For the start of a release, before it is
		///published: at a practice that uses none of the companies the API is not asked. funcGetCapabilities throws ApiException, or returns null, when the API does not say what it serves.</summary>
		public static string GetReasonNotToPublish(Func<SystemCapabilities?> funcGetCapabilities) {
			return GetReasonNotToPublish(GetInUse(),funcGetCapabilities);
		}

		///<summary>With its input, for the tests.</summary>
		public static string GetReasonNotToPublish(IReadOnlyList<CardCompany> listCardCompaniesInUse,Func<SystemCapabilities?> funcGetCapabilities) {
			if(listCardCompaniesInUse.Count==0) {
				return "";
			}
			SystemCapabilities? systemCapabilities=null;
			string reason="";
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-PAYMENTS: what the API serves for the card companies could not be read: "+ex.ToLogLine());
				reason=" ("+ex.Message.TrimEnd('.')+")";
			}
			if(systemCapabilities==null) {
				return "The OpenPMS API could not be asked whether it can run card payments through "+Join(listCardCompaniesInUse)+reason+". Ask the administrator to check it, then try again.";
			}
			List<CardCompany> listNotServed=listCardCompaniesInUse.Where(x => GetFeaturesMissing(systemCapabilities,x).Count>0).ToList();
			List<CardCompany> listNotSwitched=listCardCompaniesInUse.Except(listNotServed).Where(x => !ApiRouting.IsFeatureServed(systemCapabilities,CardServerCalls.ResourcePath,GetFeatureSwitchedOver(x))).ToList();
			List<string> listTexts=new List<string>();
			if(listNotServed.Count>0) {
				listTexts.Add("The OpenPMS API of this practice can't run all card payments through "+Join(listNotServed)+" yet. Ask the administrator to update it.");
			}
			if(listNotSwitched.Count>0) {
				listTexts.Add("Card payments through "+Join(listNotSwitched)+" are not switched over to the OpenPMS API yet. Ask the administrator to switch them over in its settings.");
			}
			return listTexts.Count==0 ? "" : string.Join(" ",listTexts)+" Until then this version can't charge, void or refund cards there.";
		}

		private static string Join(IReadOnlyList<CardCompany> listCardCompanies) {
			List<string> listNames=listCardCompanies.Select(x => CardListText.GetCompanyName(x)).ToList();
			return listNames.Count==1 ? listNames[0] : string.Join(", ",listNames.Take(listNames.Count-1))+" and "+listNames.Last();
		}
		#endregion The practice
	}
}
