// The sensor software's display image beside the 16-bit original (docs/specs/xray-display-rendering.md, package IMG-DISP-2): the link between the
// two documents of one X-ray (documentpair), written by the capture saver and removed with either document.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;

namespace OpenPmsDentalBusiness {
	///<summary>The links between an X-ray's 16-bit original and its working image (documentpair, one row per pair, each document in at most one
	///pair). Every statement runs with parameters on a connection of its own; Middle Tier aware. Not cached. An annex of the documents area, like
	///DocumentAdjusts: Documents.Delete removes the rows that name the document, so no link outlives a document, whatever window deleted it. A link
	///is used only when both documents exist and belong to the same patient (GetLink); a row whose documents are gone is deleted when found.</summary>
	public class DocumentPairs {
		///<summary>The longest values written (the columns' lengths).</summary>
		public const int CAPTURE_ID_LENGTH_MAX=255;
		public const int RENDERING_LENGTH_MAX=32;
		public const int ADJUSTMENTS_LENGTH_MAX=1000;
		///<summary>What the program shows when a link cannot be used (design 4.7).</summary>
		public const string TEXT_BROKEN="The linked image is missing or belongs to another patient.";

		#region Get Methods
		///<summary>The pair that names docNum on either side, or null.</summary>
		public static DocumentPair? GetForDoc(long docNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<DocumentPair?>(MethodBase.GetCurrentMethod(),docNum);
			}
			if(docNum<=0) {
				return null;
			}
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return Select(mySqlConnection,"SELECT * FROM documentpair WHERE DocNumOriginal=@docNum OR DocNumDisplay=@docNum ORDER BY DocumentPairNum",
					new MySqlParameter("@docNum",docNum)).FirstOrDefault();
			}
		}

		///<summary>The pairs that name any of listDocNums on either side, in one query.</summary>
		public static List<DocumentPair> GetForDocs(List<long> listDocNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<DocumentPair>>(MethodBase.GetCurrentMethod(),listDocNums);
			}
			List<long> listNums=(listDocNums??new List<long>()).Where(x => x>0).Distinct().ToList();
			if(listNums.Count==0) {
				return new List<DocumentPair>();
			}
			List<MySqlParameter> listParameters=new List<MySqlParameter>();
			List<string> listNames=new List<string>();
			for(int i=0;i<listNums.Count;i++) {
				listNames.Add("@doc"+i);
				listParameters.Add(new MySqlParameter("@doc"+i,listNums[i]));
			}
			string inList=string.Join(",",listNames);
			using(MySqlConnection mySqlConnection=OpenConnection()) {
				return Select(mySqlConnection,"SELECT * FROM documentpair WHERE DocNumOriginal IN("+inList+") OR DocNumDisplay IN("+inList+") "
					+"ORDER BY DocumentPairNum",listParameters.ToArray());
			}
		}
		///<summary>Where the working image of a pair is, for Image Info: the mount's description and the slot's number (0 for an unmounted item), or
		///null when mountItemNum names no item of a mount.</summary>
		public static Tuple<string,int>? GetMountPlace(long mountItemNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Tuple<string,int>?>(MethodBase.GetCurrentMethod(),mountItemNum);
			}
			if(mountItemNum<=0) {
				return null;
			}
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT mount.Description,mountitem.ItemOrder FROM mountitem INNER JOIN mount ON "
				+"mount.MountNum=mountitem.MountNum WHERE mountitem.MountItemNum=@mountItemNum",mySqlConnection))
			{
				mySqlCommand.Parameters.Add(new MySqlParameter("@mountItemNum",mountItemNum));
				using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
					if(!mySqlDataReader.Read()) {
						return null;
					}
					return Tuple.Create(mySqlDataReader.IsDBNull(0) ? "" : mySqlDataReader.GetString(0),Math.Max(0,mySqlDataReader.GetInt32(1)));
				}
			}
		}
		#endregion Get Methods

		#region Modification Methods
		///<summary>Links the pair. Its texts are bounded to the columns (the caller already bounds them); DateTCreated is the server's time when not
		///set. Throws when either document is already in a pair (the unique keys) or the insert fails. Returns the new DocumentPairNum.</summary>
		public static long Insert(DocumentPair documentPair) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				documentPair.DocumentPairNum=Meth.GetLong(MethodBase.GetCurrentMethod(),documentPair);
				return documentPair.DocumentPairNum;
			}
			if(documentPair.DocNumOriginal<=0 || documentPair.DocNumDisplay<=0 || documentPair.DocNumOriginal==documentPair.DocNumDisplay) {
				throw new ArgumentException("A document pair links two different documents.");
			}
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO documentpair (DocNumOriginal,DocNumDisplay,CaptureId,Rendering,Adjustments,"
				+"ImagingDeviceNum,DateTCreated) VALUES (@original,@display,@captureId,@rendering,@adjustments,@imagingDeviceNum,"
				+(documentPair.DateTCreated.Year>1880 ? "@dateTCreated" : "NOW()")+")",mySqlConnection))
			{
				mySqlCommand.Parameters.Add(new MySqlParameter("@original",documentPair.DocNumOriginal));
				mySqlCommand.Parameters.Add(new MySqlParameter("@display",documentPair.DocNumDisplay));
				mySqlCommand.Parameters.Add(new MySqlParameter("@captureId",Bound(documentPair.CaptureId,CAPTURE_ID_LENGTH_MAX)));
				mySqlCommand.Parameters.Add(new MySqlParameter("@rendering",Bound(documentPair.Rendering,RENDERING_LENGTH_MAX)));
				mySqlCommand.Parameters.Add(new MySqlParameter("@adjustments",Bound(documentPair.Adjustments,ADJUSTMENTS_LENGTH_MAX)));
				mySqlCommand.Parameters.Add(new MySqlParameter("@imagingDeviceNum",documentPair.ImagingDeviceNum));
				if(documentPair.DateTCreated.Year>1880) {
					mySqlCommand.Parameters.Add(new MySqlParameter("@dateTCreated",documentPair.DateTCreated));
				}
				mySqlCommand.ExecuteNonQuery();
				documentPair.DocumentPairNum=mySqlCommand.LastInsertedId;
				return documentPair.DocumentPairNum;
			}
		}

		///<summary>Deletes the rows that name docNum on either side (Documents.Delete calls it).</summary>
		public static void DeleteForDoc(long docNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),docNum);
				return;
			}
			if(docNum<=0) {
				return;
			}
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM documentpair WHERE DocNumOriginal=@docNum OR DocNumDisplay=@docNum",mySqlConnection)) {
				mySqlCommand.Parameters.Add(new MySqlParameter("@docNum",docNum));
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>Deletes one row (an undo of a failed save, a broken link found).</summary>
		public static void Delete(long documentPairNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),documentPairNum);
				return;
			}
			using(MySqlConnection mySqlConnection=OpenConnection())
			using(MySqlCommand mySqlCommand=new MySqlCommand("DELETE FROM documentpair WHERE DocumentPairNum=@num",mySqlConnection)) {
				mySqlCommand.Parameters.Add(new MySqlParameter("@num",documentPairNum));
				mySqlCommand.ExecuteNonQuery();
			}
		}
		#endregion Modification Methods

		#region Links
		///<summary>The other document of documentPair, seen from docNum: DocNumDisplay for the original and the other way round; 0 when docNum is
		///neither.</summary>
		public static long GetPartnerDocNum(DocumentPair documentPair,long docNum) {
			if(documentPair==null) {
				return 0;
			}
			if(documentPair.DocNumOriginal==docNum) {
				return documentPair.DocNumDisplay;
			}
			if(documentPair.DocNumDisplay==docNum) {
				return documentPair.DocNumOriginal;
			}
			return 0;
		}

		///<summary>The link of document, used only when both documents exist and belong to the same patient (design 4.7): the pair and the other
		///document, or null when document is in no pair. A pair whose other document is gone is deleted here and reported as broken; one whose other
		///document belongs to another patient is reported as broken and kept (Open Dental's own tools may move it back).</summary>
		public static DocumentPairLink? GetLink(Document document) {
			if(document==null || document.DocNum<=0) {
				return null;
			}
			DocumentPair? documentPair=GetForDoc(document.DocNum);
			if(documentPair==null) {
				return null;
			}
			DocumentPairLink link=new DocumentPairLink { Pair=documentPair,IsOriginal=documentPair.DocNumOriginal==document.DocNum };
			Document? documentOther=Documents.GetByNum(GetPartnerDocNum(documentPair,document.DocNum),doReturnNullIfNotFound:true);
			if(documentOther==null) {
				ODException.SwallowAnyException(() => Delete(documentPair.DocumentPairNum));
				link.IsBroken=true;
				return link;
			}
			if(documentOther.PatNum!=document.PatNum) {
				link.IsBroken=true;
				return link;
			}
			link.DocumentOther=documentOther;
			return link;
		}
		///<summary>The other documents of the pairs of listDocuments that are not in the list themselves and belong to the same patient (design 4.9:
		///deleting or moving either image of a pair takes both). Empty when none.</summary>
		public static List<Document> GetPartners(IEnumerable<Document?> listDocuments) {
			List<Document> listDocs=(listDocuments??Enumerable.Empty<Document?>()).Where(x => x!=null).Select(x => x!).ToList();
			List<long> listDocNums=listDocs.Select(x => x.DocNum).Where(x => x>0).ToList();
			List<Document> listPartners=new List<Document>();
			if(listDocNums.Count==0) {
				return listPartners;
			}
			foreach(DocumentPair documentPair in GetForDocs(listDocNums)) {
				foreach(long docNum in new[] { documentPair.DocNumOriginal,documentPair.DocNumDisplay }) {
					if(listDocNums.Contains(docNum) || listPartners.Any(x => x.DocNum==docNum)) {
						continue;
					}
					Document documentAsked=listDocs.First(x => x.DocNum==GetPartnerDocNum(documentPair,docNum));
					Document? documentPartner=Documents.GetByNum(docNum,doReturnNullIfNotFound:true);
					if(documentPartner!=null && documentPartner.PatNum==documentAsked.PatNum) {
						listPartners.Add(documentPartner);
					}
				}
			}
			return listPartners;
		}

		///<summary>Move to Patient (design 4.9, owner Q4: a pair is never split across patients). The program's move copies the selected documents to
		///the new patient and deletes the old ones; dictDocNumsCopied maps each old DocNum to its copy. For each pair of listPairs, the member that was
		///not copied (the original, which is in no mount) is copied to patientTo here, into its own category with its fields, and the two copies are
		///linked with the pair's texts. The old documents and the old link go when the caller deletes the old documents (ImageStore.DeleteDocuments
		///takes the partner). Runs on the client (file copies). Returns the new links.</summary>
		public static List<DocumentPair> CopyPairsToPatient(List<DocumentPair> listPairs,Dictionary<long,long> dictDocNumsCopied,Patient patientFrom,
			Patient patientTo)
		{
			List<DocumentPair> listNew=new List<DocumentPair>();
			string patFolderFrom=ImageStore.GetPatientFolder(patientFrom,ImageStore.GetPreferredAtoZpath());
			foreach(DocumentPair documentPair in listPairs??new List<DocumentPair>()) {
				long docNumOriginalNew;
				long docNumDisplayNew;
				dictDocNumsCopied.TryGetValue(documentPair.DocNumOriginal,out docNumOriginalNew);
				dictDocNumsCopied.TryGetValue(documentPair.DocNumDisplay,out docNumDisplayNew);
				if(docNumOriginalNew==0 && docNumDisplayNew==0) {
					continue;//neither was moved
				}
				if(docNumOriginalNew==0) {
					docNumOriginalNew=CopyToPatient(documentPair.DocNumOriginal,patFolderFrom,patientTo);
				}
				if(docNumDisplayNew==0) {
					docNumDisplayNew=CopyToPatient(documentPair.DocNumDisplay,patFolderFrom,patientTo);
				}
				if(docNumOriginalNew==0 || docNumDisplayNew==0) {
					continue;
				}
				DocumentPair documentPairNew=documentPair.Copy();
				documentPairNew.DocumentPairNum=0;
				documentPairNew.DocNumOriginal=docNumOriginalNew;
				documentPairNew.DocNumDisplay=docNumDisplayNew;
				Insert(documentPairNew);
				listNew.Add(documentPairNew);
			}
			return listNew;
		}

		///<summary>A copy of the document docNum for patientTo, in its own category and with its fields, outside any mount (as the program's paste
		///copies a document); 0 when the document is gone.</summary>
		private static long CopyToPatient(long docNum,string patFolderFrom,Patient patientTo) {
			Document? documentFrom=Documents.GetByNum(docNum,doReturnNullIfNotFound:true);
			if(documentFrom==null) {
				return 0;
			}
			byte[] byteArray=ImageStore.GetBytes(documentFrom,patFolderFrom);
			Document document=ImageStore.Import(byteArray,documentFrom.DocCategory,documentFrom.ImgType,patientTo,
				fileExtension:System.IO.Path.GetExtension(documentFrom.FileName));
			document.DateCreated=documentFrom.DateCreated;
			document.Description=documentFrom.Description;
			document.ToothNumbers=documentFrom.ToothNumbers;
			document.ProvNum=documentFrom.ProvNum;
			document.PrintHeading=documentFrom.PrintHeading;
			document.DegreesRotated=documentFrom.DegreesRotated;
			document.IsFlipped=documentFrom.IsFlipped;
			document.WindowingMin=documentFrom.WindowingMin;
			document.WindowingMax=documentFrom.WindowingMax;
			document.CropX=documentFrom.CropX;
			document.CropY=documentFrom.CropY;
			document.CropW=documentFrom.CropW;
			document.CropH=documentFrom.CropH;
			document.MountItemNum=0;
			Documents.Update(document);
			return document.DocNum;
		}
		#endregion Links

		#region Helpers
		private static string Bound(string? text,int max) {
			string value=text??"";
			return value.Length>max ? value.Substring(0,max) : value;
		}

		///<summary>A connection of its own to the database this program uses.</summary>
		private static MySqlConnection OpenConnection() {
			MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.GetCurrentConnectionString());
			try {
				mySqlConnection.Open();
			}
			catch(Exception) {
				mySqlConnection.Dispose();
				throw;
			}
			return mySqlConnection;
		}

		private static List<DocumentPair> Select(MySqlConnection mySqlConnection,string command,params MySqlParameter[] arrayParameters) {
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection)) {
				mySqlCommand.Parameters.AddRange(arrayParameters);
				using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader())
				using(DataTable table=new DataTable()) {
					table.Load(mySqlDataReader);
					return Crud.DocumentPairCrud.TableToList(table);
				}
			}
		}
		#endregion Helpers
	}

	///<summary>The words Image Info shows about a pair (design 4.9, 4.10), from the row's texts. Pure.</summary>
	public static class DocumentPairText {
		///<summary>The adjustments in words, for example "rotated 90 degrees and mirrored left to right" or "sharpen 2, rotated 90 degrees": the
		///orientation first (rotate, then flip), then the other members as name and value. "" when there are none.</summary>
		public static string DescribeAdjustments(string adjustments) {
			List<string> listOrientation=new List<string>();
			List<string> listOther=new List<string>();
			foreach(string part in (adjustments??"").Split(new[] { ';' },StringSplitOptions.RemoveEmptyEntries)) {
				int idxEquals=part.IndexOf('=');
				string name=(idxEquals<0 ? part : part.Substring(0,idxEquals)).Trim();
				string value=(idxEquals<0 ? "" : part.Substring(idxEquals+1)).Trim();
				if(name=="rotate") {
					if(value!="0") {
						listOrientation.Insert(0,"rotated "+value+" degrees");
					}
					continue;
				}
				if(name=="flip") {
					switch(value) {
						case "h": listOrientation.Add("mirrored left to right"); break;
						case "v": listOrientation.Add("mirrored top to bottom"); break;
						case "both": listOrientation.Add("mirrored both ways"); break;
					}
					continue;
				}
				if(name!="" && !name.EndsWith("...")) {
					listOther.Add(name+" "+value);
				}
			}
			string orientation=string.Join(" and ",listOrientation);
			if(listOther.Count==0) {
				return orientation;
			}
			return string.Join(", ",listOther)+(orientation=="" ? "" : ", "+orientation);
		}

		///<summary>The rendering in words staff read in Image Info: "Enhanced image from the sensor software (High Definition)" for vendor8-hd,
		///"Enhanced image from the sensor software" for vendor8, "Plain 8-bit view of the 16-bit image, made by the sensor's TWAIN source" for window8,
		///"Image from the sensor software" for another or no name. The code name goes in the tool tip (DescribeRendering).</summary>
		public static string DescribeRenderingPlain(string rendering) {
			switch((rendering??"").Trim()) {
				case "vendor8-hd": return "Enhanced image from the sensor software (High Definition)";
				case "vendor8": return "Enhanced image from the sensor software";
				case "window8": return "Plain 8-bit view of the 16-bit image, made by the sensor's TWAIN source";
				default: return "Image from the sensor software";
			}
		}

		///<summary>The rendering and its adjustments, for example "vendor8-hd, rotated 90 degrees and mirrored left to right", or "rendering not
		///reported": for support (Image Info's tool tip, Test capture).</summary>
		public static string DescribeRendering(DocumentPair documentPair) {
			string rendering=string.IsNullOrWhiteSpace(documentPair?.Rendering) ? "rendering not reported" : documentPair.Rendering;
			string adjustments=DescribeAdjustments(documentPair?.Adjustments);
			return rendering+(adjustments=="" ? "" : ", "+adjustments);
		}

		///<summary>The sentence that explains why the two images differ in orientation (design 4.10), or "" when the source did not rotate or mirror.</summary>
		public static string DescribeOrientationDifference(DocumentPair documentPair) {
			string orientation=DescribeAdjustments(string.Join(";",(documentPair?.Adjustments??"").Split(';')
				.Where(x => x.StartsWith("rotate=") || x.StartsWith("flip="))));
			return orientation=="" ? "" : "The display image was "+orientation+" by the sensor software.";
		}
	}

	///<summary>What DocumentPairs.GetLink found for a document.</summary>
	public class DocumentPairLink {
		public DocumentPair Pair=new DocumentPair();
		///<summary>The document asked about is the pair's 16-bit original.</summary>
		public bool IsOriginal;
		///<summary>The other document is gone or belongs to another patient: nothing is opened (DocumentPairs.TEXT_BROKEN).</summary>
		public bool IsBroken;
		///<summary>The other document, when the link is not broken.</summary>
		public Document? DocumentOther;
	}
}
