// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): claim attachments through the OpenPMS API. For a claim
// whose clearinghouse is the OpenPMS API, the images attached in Edit Claim (claimattach) go to the payer with the claim: the API reads them for a
// claim whose 837 has a PWK (PWK02 EL), prints them in a mailed claim's packet or a faxed claim's own mailing, and fails a claim with a file it
// cannot print (a PDF or TIFF). The program makes the attachment ID itself (OPMS and the claim number) and writes the PWK whenever the claim has an
// image or an attachment box ticked; it refuses, and warns about, files the API cannot print. Other connections are unchanged. No data kept.
// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 2): the API's rule for a secondary claim's primary EOB among its attachments (its
// is_eob_name, eob_for_claim and images_of): such an EOB may be a PDF or a JPEG, PNG, BMP, GIF or WebP picture, which the API sends; the warning
// and the refusal let it through, and name an EOB the API cannot send (a TIFF).
// CLAIM-FILES (docs/specs/claim-attach-files.md, owner 2026-12-20): a PDF's and a TIFF's pages are printed too once the API lists the feature
// AttachmentPages on /clearinghouse/mailings; a Word document is refused with how to save it as a PDF.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The rules of claim attachments for the OpenPMS API connection, kept out of the windows.</summary>
	public static class OpenPmsApiClaimAttachments {
		///<summary>The start of the attachment ID the program makes (PWK06): OPMS and the claim number.</summary>
		public const string AttachmentIdPrefix="OPMS";
		///<summary>The line in Edit Claim's Attached Files group (CLAIM-FILES: Attached Images before) for the API connection, in place of "These files will NOT be automatically sent
		///with an electronic claim." (the design's text).</summary>
		public const string TextImagesGo="Files in this list go to the payer with the claim through the OpenPMS API (by mail when the claim is faxed).";
		///<summary>The label of the attachment ID for the API connection, in place of Open Dental's "(example: NEA#1234567)".</summary>
		public const string TextAttachmentIdLabel="Attachment ID Number\r\n(made by Open PMS)";
		///<summary>The image files the API prints with a claim (the service prints images; a PDF or TIFF fails the claim). Only these are attached
		///for the API connection.</summary>
		private static readonly string[] _arrayPrintableExtensions={ ".jpg",".jpeg",".png",".bmp",".gif" };
		///<summary>CLAIM-FILES: the files whose pages the API prints once it lists FeatureAttachmentPages.</summary>
		private static readonly string[] _arrayPagedExtensions={ ".pdf",".tif",".tiff" };
		///<summary>CLAIM-FILES: the feature on ResourcePathMailings that says the API prints a PDF's and a TIFF's pages with a claim (OpenPMS-Dental-API,
		///decision 2026-12-20).</summary>
		public const string FeatureAttachmentPages="AttachmentPages";
		public const string ResourcePathMailings="/clearinghouse/mailings";
		///<summary>Tests only: decides IsAttachmentPagesServed instead of the capabilities.</summary>
		public static Func<bool>? FuncIsAttachmentPagesServedOverride { get; set; }
		///<summary>PRIMARY-EOB: what a secondary claim's primary EOB may be, which the API prints or sends (a PDF, or a JPEG, PNG, BMP, GIF or WebP
		///picture); a TIFF fails its delivery.</summary>
		private static readonly string[] _arraySendableEobExtensions={ ".pdf",".jpg",".jpeg",".png",".bmp",".gif",".webp" };
		///<summary>PRIMARY-EOB: the shown names' starts the API takes as a primary EOB, as written (case counts).</summary>
		private static readonly string[] _arrayEobPrefixes={ "PrimaryEOB_","MedicalEOB_" };
		///<summary>PRIMARY-EOB: the word the API takes in any case as a whole word.</summary>
		private const string EOB_WORD="EOB";

		///<summary>True when the clearinghouse is the OpenPMS API connection.</summary>
		public static bool IsApiConnection(Clearinghouse? clearinghouse) {
			return clearinghouse!=null && clearinghouse.CommBridge==EclaimsCommBridge.OpenPmsApi;
		}

		///<summary>The attachment ID the program makes for the claim: OPMS and the claim number (OPMS1234).</summary>
		public static string GetAttachmentId(long claimNum) {
			return AttachmentIdPrefix+claimNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>True when the claim has something attached, the conditions of its PWK: an image in Edit Claim's list, a count (radiographs, oral
		///images, models) or a box ticked (EoB, Narrative, Perio Chart, Misc Support Data). By Mail and Electronically alone are not attachments.</summary>
		public static bool HasAttachments(Claim claim) {
			if(claim.Attachments!=null && claim.Attachments.Count>0) {
				return true;
			}
			if(claim.Radiographs>0 || claim.AttachedImages>0 || claim.AttachedModels>0) {
				return true;
			}
			string[] arrayFlags=(claim.AttachedFlags??"").Split(',');
			return arrayFlags.Any(x => x=="EoB" || x=="Note" || x=="Perio" || x=="Misc");
		}

		///<summary>The file's extension, lower case (".pdf"), or "" when it has none.</summary>
		private static string GetExtension(string? fileName) {
			if(string.IsNullOrWhiteSpace(fileName)) {
				return "";
			}
			try {
				return Path.GetExtension(fileName.Trim()).ToLowerInvariant();
			}
			catch(ArgumentException) {//A name with characters a path cannot have.
				return "";
			}
		}

		///<summary>True when the API can print the file with the claim: a JPEG, PNG, BMP or GIF image, by its name's extension; CLAIM-FILES: a PDF or
		///TIFF too once the API prints their pages (IsAttachmentPagesServed).</summary>
		public static bool IsPrintable(string? fileName) {
			string extension=GetExtension(fileName);
			if(_arrayPrintableExtensions.Contains(extension,StringComparer.Ordinal)) {
				return true;
			}
			return _arrayPagedExtensions.Contains(extension,StringComparer.Ordinal) && IsAttachmentPagesServed();
		}

		///<summary>CLAIM-FILES: whether the capabilities this sign-in's session read list FeatureAttachmentPages on ResourcePathMailings. False when they
		///could not be read or no session is open. Sends nothing, never throws.</summary>
		public static bool IsAttachmentPagesServed() {
			if(FuncIsAttachmentPagesServedOverride!=null) {
				return FuncIsAttachmentPagesServedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePathMailings,FeatureAttachmentPages);
		}

		///<summary>Why a file cannot be attached for the API connection, or "" when it can. fileName is the attachment's file name (its extension is
		///what counts).</summary>
		public static string GetRefusal(string? fileName) {
			if(IsPrintable(fileName)) {
				return "";
			}
			string extension=GetExtension(fileName);
			if(extension==".doc" || extension==".docx") {//CLAIM-FILES: printing a Word document needs Word
				return Lans.g("OpenPmsApiClaimAttachments","The OpenPMS API cannot print a Word document with the claim, so it was not attached. In Word, "
					+"save it as a PDF (File, Save As, PDF), then attach the PDF.");
			}
			return Lans.g("OpenPmsApiClaimAttachments","The OpenPMS API cannot print")+" "+DescribeKind(GetExtension(fileName))+" "
				+Lans.g("OpenPmsApiClaimAttachments","with the claim, so it was not attached. Attach an image instead (JPEG, PNG, BMP or GIF).");
		}

		///<summary>CLAIM-FILES: a refusal of the API that is about one attachment names it so, with claimattach.ClaimAttachNum: "the claim's attachment 12 is larger than the clearinghouse prints (32 MB)". Any other
		///number is none.</summary>
		private static readonly Regex _regexAttachment=new Regex(@"\battachment ([0-9]+)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

		///<summary>CLAIM-FILES: why the API did not send the claim, with the file's shown name after the attachment's number: "the claim's attachment 12 (narrative.pdf) is larger than ...". The text as it is for a
		///number that none of the claim's attachments has. For the screen only: a file's name may name the patient. A second time changes nothing.</summary>
		public static string NameAttachments(string? reason,IEnumerable<ClaimAttach>? listClaimAttaches) {
			string text=reason??"";
			if(text=="" || listClaimAttaches==null) {
				return text;
			}
			List<ClaimAttach> listNamed=listClaimAttaches.Where(x => x.ClaimAttachNum>0 && !string.IsNullOrWhiteSpace(x.DisplayedFileName)).ToList();
			Match match=_regexAttachment.Match(text);
			while(match.Success) {
				int place=match.Index+match.Length;
				if(place==text.Length && text.Length==OpenPmsApiClaimDelivery.MaxReasonLength) {//the text was cut there, and the number may have lost digits
					return text;
				}
				ClaimAttach? claimAttach=long.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long claimAttachNum) ? listNamed.Find(x => x.ClaimAttachNum==claimAttachNum) : null;
				if(claimAttach!=null) {
					string name=" ("+claimAttach.DisplayedFileName+")";
					if(string.CompareOrdinal(text,place,name,0,name.Length)!=0) {
						text=text.Insert(place,name);
					}
					place+=name.Length;//the name is not looked through: a file can be called "attachment 13"
				}
				match=_regexAttachment.Match(text,place);
			}
			return text;
		}

		///<summary>"a PDF", "a TIFF image", or "this kind of file (.ext)".</summary>
		private static string DescribeKind(string extension) {
			switch(extension) {
				case ".pdf":
					return Lans.g("OpenPmsApiClaimAttachments","a PDF");
				case ".tif":
				case ".tiff":
					return Lans.g("OpenPmsApiClaimAttachments","a TIFF image");
				case "":
					return Lans.g("OpenPmsApiClaimAttachments","a file without an extension");
				default:
					return Lans.g("OpenPmsApiClaimAttachments","this kind of file")+" ("+extension+")";
			}
		}

		///<summary>PRIMARY-EOB: true when the API takes a file of this shown name as a primary EOB (its is_eob_name): the name starts with PrimaryEOB_
		///or MedicalEOB_ as written, or has EOB in any case as a whole word, where the characters before and after it, when there are any, are not
		///letters (char.IsLetter); digits, _, -, . and spaces are boundaries.</summary>
		public static bool IsEobName(string? displayedFileName) {
			if(string.IsNullOrEmpty(displayedFileName)) {
				return false;
			}
			if(_arrayEobPrefixes.Any(x => displayedFileName.StartsWith(x,StringComparison.Ordinal))) {
				return true;
			}
			int idx=displayedFileName.IndexOf(EOB_WORD,StringComparison.OrdinalIgnoreCase);
			while(idx>=0) {
				int idxAfter=idx+EOB_WORD.Length;
				bool isBoundaryBefore=idx==0 || !char.IsLetter(displayedFileName[idx-1]);
				bool isBoundaryAfter=idxAfter>=displayedFileName.Length || !char.IsLetter(displayedFileName[idxAfter]);
				if(isBoundaryBefore && isBoundaryAfter) {
					return true;
				}
				idx=displayedFileName.IndexOf(EOB_WORD,idx+1,StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}

		///<summary>PRIMARY-EOB: true when the attachment is the claim's primary EOB by the API's rule (its eob_for_claim): the claim is a secondary
		///(ClaimType S) and the attachment's shown name is an EOB's (IsEobName). A tertiary claim is not covered.</summary>
		public static bool IsEob(string? claimType,ClaimAttach? claimAttach) {
			return claimType=="S" && claimAttach!=null && IsEobName(claimAttach.DisplayedFileName);
		}

		///<summary>PRIMARY-EOB: true when the API can send the file as a secondary claim's primary EOB: a PDF, or a JPEG, PNG, BMP, GIF or WebP
		///picture, by its name's extension.</summary>
		public static bool IsSendableEob(string? fileName) {
			return _arraySendableEobExtensions.Contains(GetExtension(fileName),StringComparer.Ordinal);
		}

		///<summary>PRIMARY-EOB: true when the claim already has an attachment the API takes as its primary EOB (and may send).</summary>
		public static bool HasEobAttached(string? claimType,IEnumerable<ClaimAttach>? listClaimAttaches) {
			return listClaimAttaches!=null && listClaimAttaches.Any(x => IsEob(claimType,x) && IsSendableEob(x.ActualFileName));
		}

		///<summary>PRIMARY-EOB: why the attachment cannot be attached to the claim for the API connection, or "" when it can: a secondary's primary EOB
		///the API may send (IsEob, IsSendableEob) is let through; everything else is refused as GetRefusal(fileName) refuses it.</summary>
		public static string GetRefusal(string? claimType,ClaimAttach claimAttach) {
			if(IsEob(claimType,claimAttach) && IsSendableEob(claimAttach.ActualFileName)) {
				return "";
			}
			return GetRefusal(claimAttach.ActualFileName);
		}

		///<summary>PRIMARY-EOB: the Warnings column's text for the claim's attachments: nothing about a secondary's primary EOB the API may send;
		///"Attached EOB the OpenPMS API cannot send (.tif)" for one it cannot; the files it cannot print as GetWarning(list) names them (every file on
		///a primary claim, every file that is not the EOB). The two parts are joined by a comma, as the column joins its warnings. File names are not
		///shown.</summary>
		public static string GetWarning(string? claimType,IEnumerable<ClaimAttach>? listClaimAttaches) {
			if(listClaimAttaches==null) {
				return "";
			}
			List<ClaimAttach> listEobsUnsendable=new List<ClaimAttach>();
			List<ClaimAttach> listOthers=new List<ClaimAttach>();
			foreach(ClaimAttach claimAttach in listClaimAttaches) {
				if(!IsEob(claimType,claimAttach)) {
					listOthers.Add(claimAttach);
				}
				else if(!IsSendableEob(claimAttach.ActualFileName)) {
					listEobsUnsendable.Add(claimAttach);
				}
			}
			List<string> listParts=new List<string>();
			if(listEobsUnsendable.Count>0) {
				string extensions=DescribeExtensions(listEobsUnsendable);
				listParts.Add(listEobsUnsendable.Count==1 ? "Attached EOB the OpenPMS API cannot send ("+extensions+")"
					: listEobsUnsendable.Count.ToString(CultureInfo.InvariantCulture)+" attached EOBs the OpenPMS API cannot send ("+extensions+")");
			}
			string warningOthers=GetWarning(listOthers);
			if(warningOthers!="") {
				listParts.Add(warningOthers);
			}
			return string.Join(",",listParts);
		}

		///<summary>The attachments' distinct extensions, "?" for none, comma separated.</summary>
		private static string DescribeExtensions(IEnumerable<ClaimAttach> listClaimAttaches) {
			return string.Join(", ",listClaimAttaches.Select(x => GetExtension(x.ActualFileName)).Select(x => x=="" ? "?" : x).Distinct());
		}

		///<summary>The Warnings column's text for the claim's attachments the API cannot print, or "": "Attached file the OpenPMS API cannot print
		///(.pdf)", or the count and the extensions when there are several. File names are not shown (they may name the patient).</summary>
		public static string GetWarning(IEnumerable<ClaimAttach>? listClaimAttaches) {
			if(listClaimAttaches==null) {
				return "";
			}
			List<ClaimAttach> listUnprintable=listClaimAttaches.Where(x => !IsPrintable(x.ActualFileName)).ToList();
			if(listUnprintable.Count==0) {
				return "";
			}
			string extensions=DescribeExtensions(listUnprintable);
			if(listUnprintable.Count==1) {
				return "Attached file the OpenPMS API cannot print ("+extensions+")";
			}
			return listUnprintable.Count.ToString(CultureInfo.InvariantCulture)+" attached files the OpenPMS API cannot print ("+extensions+")";
		}
	}
}
