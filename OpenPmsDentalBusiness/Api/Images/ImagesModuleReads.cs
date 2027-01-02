// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, section 15): the Images module's patient and list from getImagesModule, and the list that somebody chooses an image from
// (getImagesToChoose). Both have the same rows; here they are made into the table that Documents.GetTreeListTableForPatient reads from the database, so that the list draws the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>The question for one patient's images. Two are equal when they ask the same.</summary>
	public sealed class ImagesModuleQuestion:IApiScreenAsked,IEquatable<ImagesModuleQuestion> {
		private const string PARTS="List";
		public long PatNum { get; }
		///<summary>What is shared with the patient, and the before and afters (docs/specs/share-images.md): only of a server that has them (ImageShareCalls.IsServed).</summary>
		public bool IsWithShares { get; }

		public ImagesModuleQuestion(long patNum,bool isWithShares=false) {
			PatNum=patNum;
			IsWithShares=isWithShares;
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetImagesModule) { PathValues=ImagesCalls.Path(nameof(PatNum),PatNum),Query=new[] { KeyValuePair.Create("Parts",IsWithShares ? PARTS+","+ImageShareCalls.PartShares : PARTS) } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(new[] { "Parts" },funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		public bool Equals(ImagesModuleQuestion? other) {
			return other!=null && PatNum==other.PatNum && IsWithShares==other.IsWithShares;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ImagesModuleQuestion);
		}

		public override int GetHashCode() {
			return PatNum.GetHashCode();
		}
	}

	///<summary>An answer, made into what the module shows off the window's thread.</summary>
	public sealed class ImagesModuleData {
		private static readonly string _operationId=ApiOperations.GetImagesModule.OperationId;
		public ImagesModuleQuestion Question { get; }
		public DbFamily Family { get; }
		public DbPatient Patient { get; }
		///<summary>What the list takes (ImagesTable). In the practice's order, by date up or down.</summary>
		public DataTable TableImages { get; }
		///<summary>These three are null when they were not asked for.</summary>
		public IReadOnlyList<ImageShare>? Shares { get; }
		public IReadOnlyList<ImageComparison>? Comparisons { get; }
		public IReadOnlyList<ImagesModulePortalReadersItem>? PortalReaders { get; }

		///<summary>Throws ApiException when a part is missing or cannot be read.</summary>
		public ImagesModuleData(ImagesModuleQuestion imagesModuleQuestion,JsonObject jsonObject) {
			Question=imagesModuleQuestion;
			ImagesModule imagesModule;
			try {
				imagesModule=jsonObject.Deserialize<ImagesModule>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			Family=FamilyAnswers.ReadFamily(jsonObject,imagesModule.MemberFacts,_operationId);
			Patient=Family.GetPatient(imagesModuleQuestion.PatNum)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"the patient");
			TableImages=ImagesTable.Make(imagesModule.Images??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ImagesModule.Images)),PrefC.GetBool(PrefName.ImagingOrderDescending));
			if(imagesModuleQuestion.IsWithShares) {
				Shares=imagesModule.Shares??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ImagesModule.Shares));
				Comparisons=imagesModule.Comparisons??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ImagesModule.Comparisons));
				PortalReaders=imagesModule.PortalReaders??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(ImagesModule.PortalReaders));
			}
		}

		///<summary>The newest document of a category, for the patient's picture where no answer has it already (Picture of getFamilyModule, PictureDocNum of the schedule): with its numbers and its file's name alone. Null when there is
		///none, when the user has no right to the images or when there is no answer: there is no picture then.</summary>
		public static OpenPmsDentalBusiness.Document? TryGetNewest(long patNum,long docCategory) {
			try {
				JsonObject jsonObject=SetupLists.SetupListCalls.Send<JsonObject>(new ImagesModuleQuestion(patNum).MakeCall()).Value!;
				ImagesModuleRow? row=(jsonObject.Deserialize<ImagesModule>(ApiJson.Options)?.Images??new List<ImagesModuleRow>()).Where(x => x.DocNum>0 && x.DocCategory==docCategory)
					.OrderByDescending(x => x.DateCreated).ThenByDescending(x => x.DocNum).FirstOrDefault();
				return row==null ? null : new OpenPmsDentalBusiness.Document { DocNum=row.DocNum!.Value,PatNum=patNum,DocCategory=docCategory,FileName=row.FileName??"" };
			}
			catch(Exception ex) when(ex is ApiException || ex is JsonException) {
				ApiLog.Write("Images: the patient's picture was not found: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				return null;
			}
		}
	}

	///<summary>The pictures on a sheet that is filled here (SheetFiller): of each category the patient's newest.</summary>
	public static class SheetPictureReads {
		///<summary>Empty when the user has no right to the images or when there is no answer: the sheet has no picture then.</summary>
		public static List<ImagesModuleRow> TryGetRows(long patNum) {
			try {
				return SetupLists.SetupListCalls.Send<JsonObject>(new ImagesModuleQuestion(patNum).MakeCall()).Value!.Deserialize<ImagesModule>(ApiJson.Options)?.Images??new List<ImagesModuleRow>();
			}
			catch(Exception ex) when(ex is ApiException || ex is JsonException) {
				ApiLog.Write("Images: the pictures of a sheet were not found: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
				return new List<ImagesModuleRow>();
			}
		}

		///<summary>What the field of such a picture holds: the document's number, "MountNum:" with the mount's, or "" for none. Of the same time the mount.</summary>
		public static string GetFieldValue(IEnumerable<ImagesModuleRow> enumerableRows,long docCategory) {
			ImagesModuleRow? row=enumerableRows.Where(x => x.DocCategory==docCategory && !(x.MountItemNum>0) && (x.DocNum>0 || x.MountNum>0)).OrderByDescending(x => x.DateCreated)
				.ThenByDescending(x => x.MountNum??0).ThenByDescending(x => x.DocNum??0).FirstOrDefault();
			return row==null ? "" : row.MountNum>0 ? "MountNum:"+row.MountNum.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
				: row.DocNum!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}
	}

	///<summary>The rows of a list of images as the lists on the screen take them: the columns of Documents.GetTreeListTableForPatient, and what the API says of an image besides.</summary>
	public static class ImagesTable {
		public const string COLUMN_FILE_NAME="FileName";
		///<summary>"1": there is a small picture that shows the image as it looks now; "0": there is none; "": the file store did not say.</summary>
		public const string COLUMN_HAS_SMALL="HasSmallPicture";
		///<summary>Changes with the small picture.</summary>
		public const string COLUMN_SMALL_VERSION="SmallPictureVersion";

		///<summary>By category, then by date (down with isDescending), then documents before mounts, then by number. An image whose category is none is shown in the first one.</summary>
		public static DataTable Make(IEnumerable<ImagesModuleRow> enumerableRows,bool isDescending) {
			DataTable table=new DataTable("DocumentList");
			foreach(string name in new[] { "DocNum","MountNum","DocCategory","DateCreated","idxCategory","description","ImgType",COLUMN_FILE_NAME,COLUMN_HAS_SMALL,COLUMN_SMALL_VERSION }) {
				table.Columns.Add(name);
			}
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ImageCats);
			long defNumFirst=Defs.GetFirstForCategory(DefCat.ImageCats,true)?.DefNum??0;
			List<(ImagesModuleRow row,int idxCategory,DateTime date)> listRows=enumerableRows.Select(x => {
				int idxCategory=listDefs.FindIndex(y => y.DefNum==x.DocCategory);
				DateTime dateCreated=x.DateCreated==null ? DateTime.MinValue : PracticeClock.FromApi(x.DateCreated.Value);
				return (x,idxCategory<0 ? listDefs.FindIndex(y => y.DefNum==defNumFirst) : idxCategory,PIn.Date(dateCreated.ToString()));
			}).Where(x => x.Item2>=0).ToList();
			IOrderedEnumerable<(ImagesModuleRow row,int idxCategory,DateTime date)> ordered=listRows.OrderBy(x => x.idxCategory);
			ordered=isDescending ? ordered.ThenByDescending(x => x.date) : ordered.ThenBy(x => x.date);
			foreach((ImagesModuleRow row,int idxCategory,DateTime date) in ordered.ThenBy(x => x.row.MountNum??0).ThenBy(x => x.row.DocNum??0)) {
				if(((row.DocNum??0)>0)==((row.MountNum??0)>0)) {
					throw ApiRowValues.MakeInvalidAnswer("the images of a patient","a row that is neither a document nor a mount");
				}
				DataRow dataRow=table.NewRow();
				dataRow["DocNum"]=row.DocNum??0;
				dataRow["MountNum"]=row.MountNum??0;
				dataRow["DocCategory"]=listDefs[idxCategory].DefNum;
				dataRow["DateCreated"]=date;
				dataRow["idxCategory"]=idxCategory;
				dataRow["description"]=row.Description;
				dataRow["ImgType"]=row.DocNum>0 && Enum.TryParse(row.ImgType,out ImageType imageType) ? (long)imageType : 0;
				dataRow[COLUMN_FILE_NAME]=row.FileName??"";
				dataRow[COLUMN_HAS_SMALL]=row.HasSmallPicture==null ? "" : row.HasSmallPicture.Value ? "1" : "0";
				dataRow[COLUMN_SMALL_VERSION]=row.SmallPictureVersion??"";
				table.Rows.Add(dataRow);
			}
			return table;
		}
	}

	///<summary>The list that somebody chooses an image from. Each throws ApiException, and waits for the answer.</summary>
	public static class ImagesToChooseReads {
		private static List<ImagesModuleRow> Read(ImageAccess imageAccess) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetImagesToChoose) { PathValues=ImagesCalls.Path("PatNum",imageAccess.PatNum),Query=imageAccess.ToQuery(isPatNumInPath:true).ToArray() };
			return SetupLists.SetupListCalls.Send<ImagesToChoose>(apiCall).Value!.Images;
		}

		///<summary>The patient's images for the list on the screen: an image in a mount is in its mount (for a claim the answer has it by itself too).</summary>
		public static DataTable GetTable(ImageAccess imageAccess) {
			return ImagesTable.Make(Read(imageAccess).Where(x => (x.MountItemNum??0)==0),PrefC.GetBool(PrefName.ImagingOrderDescending));
		}

		///<summary>The patient's documents for a claim's attachments, those in mounts too, each with its teeth, or those of its place in the mount.</summary>
		public static List<ImagesModuleRow> GetForClaim(ImageAccess imageAccess) {
			return Read(imageAccess).Where(x => x.DocNum>0).ToList();
		}

		///<summary>The patient's documents for a list of medications, those in mounts and the chart letters too, as Documents.GetAllWithPat gives them: by date.</summary>
		public static List<ImagesModuleRow> GetForMedications(long patNum) {
			return Read(new ImageAccess(ImageChosenFor.Medications,patNum)).Where(x => x.DocNum>0).ToList();
		}
	}
}
