// The sentences of the windows Before and After and Share with Patient (docs/specs/share-images.md): who sees it, whose name the button has, and what happened since.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.ImageShares {
	public static class ShareTexts {
		public const int CaptionMax=500;
		public const int TitleMax=100;
		public const int LabelMax=30;
		///<summary>What was done to the pictures, for staff. Not that the light was the same on both days: nobody can promise that.</summary>
		public const string MadeByItself="Made by itself. Colors as the camera took them, nothing touched up.";

		private static string Say(string text) {
			return Lans.g("ImageShares",text);
		}

		///<summary>"Ines Demo", "Theo Demo and Ines Demo", "Theo Demo, Ines Demo and Fran Demo".</summary>
		public static string Join(IReadOnlyList<string> listNames) {
			if(listNames.Count<2) {
				return listNames.FirstOrDefault()??"";
			}
			return string.Join(", ",listNames.Take(listNames.Count-1))+" "+Say("and")+" "+listNames[listNames.Count-1];
		}

		///<summary>Whose portal it goes to: whoever can sign in now, else the patient, for whom it waits.</summary>
		private static List<string> GetNames(SharePatient sharePatient,IReadOnlyList<PortalReader> listPortalReaders) {
			List<string> listNames=listPortalReaders.Where(x => x.CanSignIn).Select(x => x.Name).ToList();
			return listNames.Count==0 ? new List<string> { sharePatient.Name } : listNames;
		}

		public static string ToLookAt => Say("To look at");

		///<summary>"Front", else its title, else its number.</summary>
		public static string GetViewName(Comparison comparison,int idx) {
			return comparison.View!="" ? comparison.View : (comparison.Title!="" ? comparison.Title : (idx+1).ToString(CultureInfo.CurrentCulture));
		}

		///<summary>Who pressed Cancel, or closed the window, when it was on its way.</summary>
		public static string SharedAlready => Say("It was shared already before it could be stopped. Stop Sharing ends it.");
		public static string ImageChanged => Say("An image was changed meanwhile, so nothing was shared. Please look at the new pictures and share them again.");

		///<summary>The button. The name is the last thing that is read before it is pressed: with more than two people the first and how many more; all stand above it (GetWhoSees).</summary>
		public static string GetShareButton(SharePatient sharePatient,IReadOnlyList<PortalReader> listPortalReaders,int countViews=1) {
			List<string> listNames=GetNames(sharePatient,listPortalReaders);
			string names=listNames.Count<=2 ? Join(listNames) : listNames[0]+" "+Say("and")+" "+(listNames.Count-1).ToString(CultureInfo.CurrentCulture)+" "+Say("others");
			return (countViews<2 ? Say("Share with") : Say("Share all")+" "+countViews.ToString(CultureInfo.CurrentCulture)+" "+Say("with"))+" "+names;
		}

		///<summary>Everybody who will see it, and who cannot sign in yet.</summary>
		public static string GetWhoSees(SharePatient sharePatient,IReadOnlyList<PortalReader> listPortalReaders) {
			List<string> listNames=listPortalReaders.Where(x => x.CanSignIn).Select(x => x.Name).ToList();
			List<string> listNamesNotYet=listPortalReaders.Where(x => !x.CanSignIn).Select(x => x.Name).ToList();
			if(listNames.Count==0) {
				return Join(listNamesNotYet.Count==0 ? new List<string> { sharePatient.Name } : listNamesNotYet)+" "+Say("will see it in the patient portal, but nobody can sign in yet: there is no e-mail address in the chart.");
			}
			string text=Join(listNames)+" "+Say("will see it in the patient portal.");
			if(listPortalReaders.Count==1) {
				return text+" "+Say("Nobody else in the family.");
			}
			return listNamesNotYet.Count==0 ? text : text+" "+Join(listNamesNotYet)+" "+Say("can't sign in yet.");
		}

		///<summary>The box's text, or "" when nobody can be told; then whyNot says why.</summary>
		public static string GetTell(SharePatient sharePatient,IReadOnlyList<PortalReader> listPortalReaders,out string whyNot) {
			List<PortalReader> listTold=listPortalReaders.Where(x => x.NoticeWay!=NoticeWay.None).ToList();
			whyNot="";
			if(listTold.Count==0) {
				string reason=listPortalReaders.Select(x => x.NoNotice).FirstOrDefault(x => x!="")??"";
				whyNot=Say("No message is sent")+(reason=="" ? "." : ": "+reason);
				return "";
			}
			bool isEmail=listTold.Any(x => x.NoticeWay==NoticeWay.Email);
			bool isText=listTold.Any(x => x.NoticeWay==NoticeWay.Text);
			if(listPortalReaders.Count==1) {
				string who=listPortalReaders[0].PatNum==sharePatient.PatNum ? Say("the patient") : listPortalReaders[0].Name;
				return Say("Tell")+" "+who+" "+(isEmail ? Say("by e-mail") : Say("by text"));
			}
			return isEmail && isText ? Say("Tell them by e-mail and text") : (isEmail ? Say("Tell them by e-mail") : Say("Tell them by text"));
		}

		///<summary>The Chart's menu, at a completed procedure: whether there is a before and after of it, or what is missing for one.</summary>
		public static string GetChartMenu(OpenPmsDentalBusiness.Api.ChartModuleBeforeAndAfterItem item) {
			string text=Say("Before and After");
			if(item.ComparisonNums.Count>0) {
				return item.IsShared==true ? text+" ("+Say("shared")+")..." : (item.State==nameof(ComparisonState.Ready) ? text+" ("+Say("ready")+")..." : text+"...");
			}
			switch(item.Missing) {
				case "Before":
					return text+": "+Say("there is no picture from before it");
				case "After":
					return text+": "+Say("there is no picture after it yet");
				case "Both":
					return text+": "+Say("there are no pictures of these teeth");
				default:
					return text+": "+Say("the pictures did not fit together");
			}
		}

		public static string GetPatientLine(SharePatient sharePatient) {
			return sharePatient.Name+(sharePatient.Age==null ? "" : ", "+sharePatient.Age.Value.ToString(CultureInfo.CurrentCulture)+" "+Say("years"))+", #"+sharePatient.PatNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>"Shared since 12/28/2026 by Fran Dummy. Not opened yet."</summary>
		public static string GetSince(SharedImage sharedImage) {
			string text=Say("Shared since")+" "+sharedImage.DateTimeShared.ToShortDateString()+(sharedImage.SharedBy=="" ? "" : " "+Say("by")+" "+sharedImage.SharedBy)+". ";
			if(sharedImage.Looks==0 || sharedImage.DateTimeLastLook==null) {
				text+=Say("Not opened yet.");
			}
			else {
				text+=Say("Opened")+(sharedImage.LookedBy=="" ? "" : " "+Say("by")+" "+sharedImage.LookedBy)+", "+Say("last on")+" "+sharedImage.DateTimeLastLook.Value.ToShortDateString()+".";
			}
			return sharedImage.HasChanged ? text+" "+Say("Changed since then: the patient sees the earlier picture.") : text;
		}

		///<summary>Above a picture: "Before - 11/3/2026".</summary>
		public static string GetLabel(ComparisonSide comparisonSide,bool showsDates) {
			return !showsDates || comparisonSide.DateCreated==null ? comparisonSide.Label : comparisonSide.Label+" - "+comparisonSide.DateCreated.Value.ToShortDateString();
		}

		///<summary>Why the server isn't sure, or "".</summary>
		public static string GetDoubt(ComparisonDoubt comparisonDoubt) {
			switch(comparisonDoubt) {
				case ComparisonDoubt.FewParts:
					return Say("There is little to go by in them.");
				case ComparisonDoubt.TwoWays:
					return Say("They fit in two ways, perhaps one is mirrored.");
				case ComparisonDoubt.LittleInCommon:
					return Say("They have little in common.");
				case ComparisonDoubt.AnotherAngle:
					return Say("Taken from another angle.");
				case ComparisonDoubt.OtherPicture:
					return Say("By the records they show different teeth.");
				case ComparisonDoubt.ImageChanged:
					return Say("One of the two images was changed since.");
				case ComparisonDoubt.OneJaw:
					return Say("Only the upper or the lower teeth fit, as the mouth was open differently.");
				default:
					return "";
			}
		}

		///<summary>Below the slider: how the two came to lie as they do, and what is open.</summary>
		public static string GetHowLinedUp(Comparison comparison) {
			if(comparison.LinedUpBy==ComparisonLinedUpBy.Person) {
				return Say("Lined up by hand.");
			}
			if(comparison.LinedUpBy==ComparisonLinedUpBy.Points) {
				return Say("Lined up by the places you marked.");
			}
			if(comparison.Doubt==ComparisonDoubt.None && comparison.IsSure) {
				string fit=comparison.Fit==ComparisonFit.Upper ? " "+Say("The upper teeth lie on each other.") : (comparison.Fit==ComparisonFit.Lower ? " "+Say("The lower teeth lie on each other.") : "");
				return Say(MadeByItself)+fit;
			}
			string reason=GetDoubt(comparison.Doubt);
			return Say("Not sure that they lie right.")+(reason=="" ? "" : " "+reason)+" "+Say("If they don't, click Match Two Points.");
		}
	}
}
