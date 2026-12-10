// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): claim attachments through the OpenPMS API. For a claim
// whose clearinghouse is the OpenPMS API, the images attached in Edit Claim (claimattach) go to the payer with the claim: the API reads them for a
// claim whose 837 has a PWK (PWK02 EL), prints them in a mailed claim's packet or a faxed claim's own mailing, and fails a claim with a file it
// cannot print (a PDF or TIFF). The program makes the attachment ID itself (OPMS and the claim number) and writes the PWK whenever the claim has an
// image or an attachment box ticked; it refuses, and warns about, files the API cannot print. Other connections are unchanged. No data kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The rules of claim attachments for the OpenPMS API connection, kept out of the windows.</summary>
	public static class OpenPmsApiClaimAttachments {
		///<summary>The start of the attachment ID the program makes (PWK06): OPMS and the claim number.</summary>
		public const string AttachmentIdPrefix="OPMS";
		///<summary>The line in Edit Claim's Attached Images group for the API connection, in place of "These images will NOT be automatically sent
		///with an electronic claim." (the design's text).</summary>
		public const string TextImagesGo="Images in this list go to the payer with the claim through the OpenPMS API (by mail when the claim is faxed).";
		///<summary>The label of the attachment ID for the API connection, in place of Open Dental's "(example: NEA#1234567)".</summary>
		public const string TextAttachmentIdLabel="Attachment ID Number\r\n(made by Open PMS)";
		///<summary>The image files the API prints with a claim (the service prints images; a PDF or TIFF fails the claim). Only these are attached
		///for the API connection.</summary>
		private static readonly string[] _arrayPrintableExtensions={ ".jpg",".jpeg",".png",".bmp",".gif" };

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

		///<summary>True when the API can print the file with the claim: a JPEG, PNG, BMP or GIF image, by its name's extension.</summary>
		public static bool IsPrintable(string? fileName) {
			return _arrayPrintableExtensions.Contains(GetExtension(fileName),StringComparer.Ordinal);
		}

		///<summary>Why a file cannot be attached for the API connection, or "" when it can. fileName is the attachment's file name (its extension is
		///what counts).</summary>
		public static string GetRefusal(string? fileName) {
			if(IsPrintable(fileName)) {
				return "";
			}
			return Lans.g("OpenPmsApiClaimAttachments","The OpenPMS API cannot print")+" "+DescribeKind(GetExtension(fileName))+" "
				+Lans.g("OpenPmsApiClaimAttachments","with the claim, so it was not attached. Attach an image instead (JPEG, PNG, BMP or GIF).");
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
			string extensions=string.Join(", ",listUnprintable.Select(x => GetExtension(x.ActualFileName)).Select(x => x=="" ? "?" : x).Distinct());
			if(listUnprintable.Count==1) {
				return "Attached file the OpenPMS API cannot print ("+extensions+")";
			}
			return listUnprintable.Count.ToString(CultureInfo.InvariantCulture)+" attached files the OpenPMS API cannot print ("+extensions+")";
		}
	}
}
