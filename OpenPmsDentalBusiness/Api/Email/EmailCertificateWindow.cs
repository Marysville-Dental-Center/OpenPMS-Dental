// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6; OpenPMS-Dental-API-Service docs/email-area.md): the Certificate window of Edit Email
// Address (FormEmailCertRegister) over the OpenPMS API. The Direct provider's certificate (.pfx or .p12 with its password) and its trust anchor are
// imported once into the practice's key store at the API, instead of each computer's Windows store; Check is the import's dry run. Kept out of the
// window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>A file read for an import: its bytes in base64, or the reason it was refused.</summary>
	public sealed class EmailCertificateFile {
		public string Base64="";
		public string Error="";
	}

	public static class EmailCertificateWindow {
		///<summary>The largest certificate file read: the specification's bound on Pkcs12 (200000 base64 characters).</summary>
		public const int MaxBytesPkcs12=150000;
		///<summary>The largest trust anchor file read: the bound on Certificate (100000 base64 characters).</summary>
		public const int MaxBytesAnchor=75000;
		///<summary>409: an import would replace certificates not named in ReplaceThumbprints.</summary>
		public const string CodeWouldReplace="would_replace";

		///<summary>Reads a certificate file the user picked: refused as a whole when it is missing, empty or larger than maxBytes.</summary>
		public static EmailCertificateFile ReadFile(string filePath,int maxBytes) {
			EmailCertificateFile emailCertificateFile=new EmailCertificateFile();
			if(string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) {
				emailCertificateFile.Error=Lans.g("EmailCertificates","Choose the file first.");
				return emailCertificateFile;
			}
			FileInfo fileInfo=new FileInfo(filePath);
			if(fileInfo.Length==0 || fileInfo.Length>maxBytes) {
				emailCertificateFile.Error=Lans.g("EmailCertificates","The file is empty or too large to be a certificate file.");
				return emailCertificateFile;
			}
			try {
				emailCertificateFile.Base64=Convert.ToBase64String(File.ReadAllBytes(filePath));
			}
			catch(IOException ex) {
				emailCertificateFile.Error=Lans.g("EmailCertificates","The file could not be read")+": "+ex.Message;
			}
			catch(UnauthorizedAccessException ex) {
				emailCertificateFile.Error=Lans.g("EmailCertificates","The file could not be read")+": "+ex.Message;
			}
			return emailCertificateFile;
		}

		///<summary>One certificate on one line: subject, purpose, binding, dates and thumbprint.</summary>
		public static string DescribeShort(EmailCertificate emailCertificate) {
			string text=emailCertificate.Subject;
			if(!string.IsNullOrEmpty(emailCertificate.Purpose)) {
				text+=", "+GetPurposeText(emailCertificate.Purpose!);
			}
			if(!string.IsNullOrEmpty(emailCertificate.Binding)) {
				text+=", "+Lans.g("EmailCertificates","for the")+" "+emailCertificate.Binding!.ToLowerInvariant();
			}
			text+=", "+Lans.g("EmailCertificates","valid until")+" "+emailCertificate.NotAfter.LocalDateTime.ToShortDateString();
			if(emailCertificate.IsValidToday==false) {
				text+=" ("+Lans.g("EmailCertificates","not valid today")+")";
			}
			return text+", "+emailCertificate.Thumbprint;
		}

		private static string GetPurposeText(string purpose) {
			switch(purpose) {
				case "Signing":
					return Lans.g("EmailCertificates","signing");
				case "Encryption":
					return Lans.g("EmailCertificates","encryption");
				case "Both":
					return Lans.g("EmailCertificates","signing and encryption");
				default:
					return purpose;
			}
		}

		///<summary>What the practice's key store holds for the address, and whether a trust anchor trusts it.</summary>
		public static string GetInStoreText(EmailApiClient emailApiClient,long emailAddressNum,string address) {
			List<EmailCertificate> listEmailCertificates=emailApiClient.ListCertificates(emailAddressNum);
			if(listEmailCertificates.Count==0) {
				return Lans.g("EmailCertificates","No certificate for this address or its domain.");
			}
			EmailTrustListItemsItem? emailTrust=emailApiClient.GetTrust(new[] { address }).FirstOrDefault();
			string trusted=emailTrust==null ? Lans.g("EmailCertificates","unknown")
				: (emailTrust.Trusted ? Lans.g("EmailCertificates","yes") : Lans.g("EmailCertificates","no"));
			return string.Join("\r\n",listEmailCertificates.Select(x => DescribeShort(x)))+"\r\n"
				+Lans.g("EmailCertificates","Trusted by a trust anchor of the practice")+": "+trusted;
		}

		///<summary>The details box after a check (the import's dry run): what is kept, what it replaces after asking, what is skipped and why.
		///</summary>
		public static string DescribeImport(EmailCertificateImport emailCertificateImport) {
			List<string> listParts=new List<string>();
			if(emailCertificateImport.Kept.Count>0) {
				listParts.Add(Lans.g("EmailCertificates","Imported")+":\r\n"+string.Join("\r\n",emailCertificateImport.Kept.Select(x => DescribeShort(x))));
			}
			if(emailCertificateImport.Replaced.Count>0) {
				listParts.Add(Lans.g("EmailCertificates","Replaces, after asking")+":\r\n"
					+string.Join("\r\n",emailCertificateImport.Replaced.Select(x => DescribeShort(x))));
			}
			if(emailCertificateImport.Skipped.Count>0) {
				listParts.Add(Lans.g("EmailCertificates","Not imported")+":\r\n"
					+string.Join("\r\n",emailCertificateImport.Skipped.Select(x => x.Thumbprint+": "+x.Reason)));
			}
			if(listParts.Count==0) {
				return Lans.g("EmailCertificates","Nothing to import.");
			}
			return string.Join("\r\n\r\n",listParts);
		}

		///<summary>The question before an import replaces the store's certificates.</summary>
		public static string GetReplaceQuestion(EmailCertificateImport emailCertificateImport) {
			return Lans.g("EmailCertificates","The import replaces these certificates of the address in the practice's key store")+":\r\n"
				+string.Join("\r\n",emailCertificateImport.Replaced.Select(x => DescribeShort(x)))+"\r\n\r\n"
				+Lans.g("EmailCertificates","Replace them?");
		}

		public static List<string> GetReplaceThumbprints(EmailCertificateImport emailCertificateImport) {
			return emailCertificateImport.Replaced.Select(x => x.Thumbprint).ToList();
		}
	}
}
