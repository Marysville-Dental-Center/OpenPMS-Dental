// Claim attachment kinds (docs/specs/claim-enclosures.md, "Radiographs from the attached images"; package CLAIM-ENCLOSURES-2; owner, 2026-12-16:
// "Yes, API connection only"). When Edit Claim attaches an image from the patient's images, the image's type (Radiograph, Photo, ...) is kept in
// the fork table claimattachkind by the attachment's file name, since Open Dental's claimattach rows are written again on every save. The
// electronic claim to the OpenPMS API reads it to say radiographs (PWK01 RB). The rules are pure and tested without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>The image type of one attachment file (a row of claimattachkind).</summary>
	public class ClaimAttachKind {
		public long ClaimAttachKindNum;
		public string ActualFileName="";
		public ImageType ImgType;
	}

	///<summary>The kinds of claim attachment files, in claimattachkind.</summary>
	public class ClaimAttachKinds {
		///<summary>The longest file name the table keeps (ActualFileName varchar(255)); a longer name is not recorded.</summary>
		public const int MAX_FILE_NAME_LENGTH=255;

		///<summary>The type to record for an image attached from the patient's images: Radiograph for a DICOM file (the program attaches its 8-bit
		///copy; DICOM is the radiographs' format), otherwise the document's own type as the Imaging module keeps it.</summary>
		public static ImageType GetKindOfDocument(ImageType imageTypeDocument,string? documentFileName) {
			if(ClaimAttachDicom.IsDicomFileName(documentFileName??"")) {
				return ImageType.Radiograph;
			}
			return imageTypeDocument;
		}

		///<summary>True when the name can be a key: not blank, at most 255 characters.</summary>
		public static bool IsRecordable(string? actualFileName) {
			return !string.IsNullOrWhiteSpace(actualFileName) && actualFileName.Length<=MAX_FILE_NAME_LENGTH;
		}

		///<summary>True when one of the attachments was recorded as a radiograph (hashSetRadiographFiles: the file names recorded as one).</summary>
		public static bool HasRadiograph(IEnumerable<ClaimAttach>? listClaimAttaches,ISet<string> hashSetRadiographFiles) {
			if(listClaimAttaches==null) {
				return false;
			}
			return listClaimAttaches.Any(x => x.ActualFileName!=null && hashSetRadiographFiles.Contains(x.ActualFileName));
		}

		///<summary>Records the type of an attachment file; a file recorded before keeps the new type. A blank or too long name records nothing.</summary>
		public static void Upsert(string actualFileName,ImageType imageType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),actualFileName,imageType);
				return;
			}
			if(!IsRecordable(actualFileName)) {
				return;
			}
			DataCore.NonQ("DELETE FROM claimattachkind WHERE ActualFileName='"+POut.String(actualFileName)+"'");
			DataCore.NonQ("INSERT INTO claimattachkind (ActualFileName,ImgType) VALUES ('"+POut.String(actualFileName)+"',"+POut.Int((int)imageType)+")");
		}

		///<summary>The file names among listActualFileNames recorded as radiographs. Empty when none is (or the list is empty).</summary>
		public static List<string> GetRadiographFileNames(List<string> listActualFileNames) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),listActualFileNames);
			}
			List<string> listFiles=new List<string>();
			List<string> listNames=listActualFileNames.Where(IsRecordable).Distinct(StringComparer.Ordinal).ToList();
			if(listNames.Count==0) {
				return listFiles;
			}
			string command="SELECT ActualFileName FROM claimattachkind WHERE ImgType="+POut.Int((int)ImageType.Radiograph)+" AND ActualFileName IN ("
				+string.Join(",",listNames.Select(x => "'"+POut.String(x)+"'"))+")";
			DataTable table=DataCore.GetTable(command);
			foreach(DataRow dataRow in table.Rows) {
				listFiles.Add(dataRow["ActualFileName"].ToString()!);
			}
			return listFiles;
		}

		///<summary>True when one of the claim's attachments was recorded as a radiograph (one query; none when it has no attachments).</summary>
		public static bool HasRadiograph(IEnumerable<ClaimAttach>? listClaimAttaches) {
			Meth.NoCheckMiddleTierRole();
			List<ClaimAttach> listAttaches=listClaimAttaches?.ToList()??new List<ClaimAttach>();
			if(listAttaches.Count==0) {
				return false;
			}
			return HasRadiograph(listAttaches,new HashSet<string>(GetRadiographFileNames(listAttaches.Select(x => x.ActualFileName??"").ToList()),
				StringComparer.Ordinal));
		}

		///<summary>The attachments of the claims (claimattach rows), in one query.</summary>
		public static List<ClaimAttach> GetAttachmentsForClaims(List<long> listClaimNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ClaimAttach>>(MethodBase.GetCurrentMethod(),listClaimNums);
			}
			List<long> listNums=listClaimNums.Where(x => x>0).Distinct().ToList();
			if(listNums.Count==0) {
				return new List<ClaimAttach>();
			}
			string command="SELECT * FROM claimattach WHERE ClaimNum IN ("+string.Join(",",listNums.Select(x => POut.Long(x)))+")";
			return Crud.ClaimAttachCrud.SelectMany(command);
		}
	}
}
