// READS-G10: the Images module (docs/port-notes/READS-IMAGES.md): a patient's list, one image and one mount with all that is shown with it, and the lists that somebody chooses an image from.
// The files are not compared here: tests/OpenPmsApiTests (ImageFilesTests) tries them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using ApiOperations=OpenPmsDentalBusiness.Api.ApiOperations;

namespace ApiTrialTests.Reads {
	public static class ImagesReads {
		public const string MODULE="Images, a patient as the module shows them";
		public const string DOCUMENT="Images, an image with what is shown with it";
		public const string MOUNT="Images, a mount with what is shown with it";
		public const string EMAIL="Images to choose from for an e-mail";
		public const string MEDICATIONS="Images to choose from for the medications";
		private const string TABLE=ReadResult.NAME+".";
		///<summary>What no window shows, and the API has not (docs/port-notes/READS-IMAGES.md): the image itself in the row, an old small picture, and a text that was read out of an image.</summary>
		private static readonly string[] _arrayNotShown=new[] { nameof(Document.RawBase64),nameof(Document.Thumbnail),nameof(Document.OcrResponseData) };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(MODULE) { Operations=new[] { ApiOperations.GetImagesModule },Rights=new[] { EnumPermType.ImagingModule },Writes=new[] { EnumPermType.ImagingModule },
				IsLineEachTime=true,IsReread=true,Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowModule(patNum),() => ShowModuleByApi(patNum)) {
					Rules=new ReadRules { Keys={ [TABLE+"Images"]="DocNum,MountNum",[TABLE+"Members"]="PatNum" } } }) };
			yield return new ReadTrial(DOCUMENT) { Operations=new[] { ApiOperations.GetDocumentView },Rights=new[] { EnumPermType.ImagingModule },
				Cases=x => GetDocNums(x).Select(docNum => {
					long patNum=Documents.GetByNum(docNum).PatNum;
					return new ReadCase("DocNum "+docNum,() => ShowDocument(docNum),() => ShowView(ImageViewReads.Get(docNum,0,patNum)));
				}) };
			yield return new ReadTrial(MOUNT) { Operations=new[] { ApiOperations.GetMountView },Rights=new[] { EnumPermType.ImagingModule },
				Cases=x => GetMountNums(x).Select(mountNum => {
					long patNum=Mounts.GetByNum(mountNum).PatNum;
					return new ReadCase("MountNum "+mountNum,() => ShowMount(mountNum),() => ShowView(ImageViewReads.Get(0,mountNum,patNum)));
				}) };
			yield return new ReadTrial(EMAIL) { Operations=new[] { ApiOperations.GetImagesToChoose },Rights=new[] { EnumPermType.EmailSend },
				Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,() => MakeImages(Documents.GetTreeListTableForPatient(patNum,PrefC.GetBool(PrefName.ImagingOrderDescending))),
					() => MakeImages(ImagesToChooseReads.GetTable(new ImageAccess(ImageChosenFor.Email,patNum)))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="DocNum,MountNum" } } }) };
			yield return new ReadTrial(MEDICATIONS) { Operations=new[] { ApiOperations.GetImagesToChoose },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,
					() => MakeForMedications(Documents.GetAllWithPat(patNum).Select(y => (y.DocNum,y.DocCategory,y.DateCreated,y.Description,y.FileName))),
					() => MakeForMedications(ImagesToChooseReads.GetForMedications(patNum).Select(y => (y.DocNum??0,y.DocCategory??0,
						y.DateCreated==null ? DateTime.MinValue : OpenPmsDentalBusiness.Api.PracticeClock.FromApi(y.DateCreated.Value),y.Description??"",y.FileName??"")))) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="DocNum" } } }) };
		}

		#region The patients, images and mounts
		///<summary>With the most images and mounts, with images whose category is hidden or none, with several of one time, with none at all, and of each status.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT PatNum FROM document WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			Add("SELECT PatNum FROM mount WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			Add("SELECT document.PatNum FROM document INNER JOIN definition ON definition.DefNum=document.DocCategory WHERE definition.IsHidden=1 AND document.PatNum>0 GROUP BY document.PatNum ORDER BY document.PatNum LIMIT 2");
			Add("SELECT document.PatNum FROM document LEFT JOIN definition ON definition.DefNum=document.DocCategory AND definition.Category="+(int)DefCat.ImageCats
				+" WHERE definition.DefNum IS NULL AND document.PatNum>0 GROUP BY document.PatNum ORDER BY document.PatNum LIMIT 2");
			Add("SELECT PatNum FROM document WHERE MountItemNum=0 AND PatNum>0 GROUP BY PatNum,DocCategory,DateCreated HAVING COUNT(*)>1 ORDER BY PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND PatNum NOT IN (SELECT PatNum FROM document) AND PatNum NOT IN (SELECT PatNum FROM mount) ORDER BY PatNum LIMIT 1");
			//An archived one is refused to whoever may not open it, which the program does before the module is asked
			foreach(PatientStatus patientStatus in Enum.GetValues<PatientStatus>().Where(x => x!=PatientStatus.Archived)) {
				Add("SELECT PatNum FROM patient WHERE PatStatus="+(int)patientStatus+" ORDER BY PatNum LIMIT 1");
			}
			HashSet<long> hashSetArchived=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus="+(int)PatientStatus.Archived));
			listPatNums=listPatNums.Distinct().Where(x => !hashSetArchived.Contains(x) && Patients.GetPat(x)!=null).ToList();
			//The program stores the first category in an image that has none when it reads the list first. That is none of the reading that is compared; with the API it is adoptPatientFiles, which the module sends.
			listPatNums.ForEach(x => Documents.GetTreeListTableForPatient(x,PrefC.GetBool(PrefName.ImagingOrderDescending)));
			return listPatNums;
		}

		///<summary>With drawings, filters, a signature, a pair, an analysis, in a mount, the newest and the oldest.</summary>
		private static List<long> GetDocNums(ReadData readData) {
			List<long> listDocNums=new List<long>();
			foreach(string command in new[] { "SELECT DocNum FROM imagedraw WHERE DocNum>0 GROUP BY DocNum ORDER BY COUNT(*) DESC,DocNum LIMIT 3","SELECT DocNum FROM documentadjust ORDER BY DocNum LIMIT 3",
				"SELECT DocNum FROM document WHERE Signature!='' ORDER BY DocNum LIMIT 2","SELECT DocNumDisplay FROM documentpair ORDER BY DocumentPairNum LIMIT 2","SELECT DocNumOriginal FROM documentpair ORDER BY DocumentPairNum LIMIT 2",
				"SELECT DocNum FROM pearlrequest ORDER BY DocNum LIMIT 2","SELECT DocNum FROM document WHERE MountItemNum>0 ORDER BY DocNum LIMIT 2","SELECT DocNum FROM document WHERE MountItemNum=0 ORDER BY DocNum LIMIT 3",
				"SELECT DocNum FROM document ORDER BY DocNum DESC LIMIT 3" }) {
				listDocNums.AddRange(readData.GetNums(command));
			}
			HashSet<long> hashSetThere=new HashSet<long>(readData.GetNums("SELECT document.DocNum FROM document INNER JOIN patient ON patient.PatNum=document.PatNum WHERE patient.PatStatus!="+(int)PatientStatus.Archived));
			return listDocNums.Distinct().Where(hashSetThere.Contains).ToList();
		}

		///<summary>With the most images, drawings and texts, one that is empty, and the newest.</summary>
		private static List<long> GetMountNums(ReadData readData) {
			List<long> listMountNums=new List<long>();
			foreach(string command in new[] { "SELECT mountitem.MountNum FROM mountitem INNER JOIN document ON document.MountItemNum=mountitem.MountItemNum GROUP BY mountitem.MountNum ORDER BY COUNT(*) DESC,mountitem.MountNum LIMIT 3",
				"SELECT MountNum FROM imagedraw WHERE MountNum>0 GROUP BY MountNum ORDER BY COUNT(*) DESC,MountNum LIMIT 2","SELECT MountNum FROM mountitem WHERE TextShowing!='' GROUP BY MountNum ORDER BY MountNum LIMIT 2",
				"SELECT MountNum FROM mount WHERE MountNum NOT IN (SELECT mountitem.MountNum FROM mountitem INNER JOIN document ON document.MountItemNum=mountitem.MountItemNum) ORDER BY MountNum LIMIT 1",
				"SELECT MountNum FROM mount ORDER BY MountNum DESC LIMIT 2" }) {
				listMountNums.AddRange(readData.GetNums(command));
			}
			HashSet<long> hashSetThere=new HashSet<long>(readData.GetNums("SELECT mount.MountNum FROM mount INNER JOIN patient ON patient.PatNum=mount.PatNum WHERE patient.PatStatus!="+(int)PatientStatus.Archived));
			return listMountNums.Distinct().Where(hashSetThere.Contains).ToList();
		}
		#endregion The patients, images and mounts

		#region What is shown
		internal static DataTable MakeRows<T>(string name,IEnumerable<T?> rows) where T:TableBase {
			DataTable table=new DataTable(name);
			List<FieldInfo> listFields=ApiRowTable.GetDbFields(typeof(T)).Where(x => !_arrayNotShown.Contains(x.Name)).ToList();
			listFields.ForEach(x => table.Columns.Add(x.Name,typeof(object)));
			foreach(T? row in rows) {
				if(row!=null) {
					table.Rows.Add(listFields.Select(x => ApiLeftOut.IsNotKnown(row,x.Name) ? ReadTable.NOT_KNOWN : x.GetValue(row)).ToArray());
				}
			}
			return table;
		}

		///<summary>The columns of the program's own question, which the list on the screen is made of.</summary>
		private static DataTable MakeImages(DataTable tableImages) {
			string[] arrayColumns=new[] { "DocNum","MountNum","DocCategory","DateCreated","idxCategory","description","ImgType" };
			DataTable table=new DataTable("Images");
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x));
			foreach(DataRow dataRow in tableImages.Rows) {
				table.Rows.Add(arrayColumns.Select(x => (object)(dataRow[x].ToString()??"")).ToArray());
			}
			return table;
		}

		///<summary>What Reconcile Medications lists.</summary>
		private static DataTable MakeForMedications(IEnumerable<(long docNum,long docCategory,DateTime dateCreated,string description,string fileName)> rows) {
			DataTable table=new DataTable("Images") { Columns={ { "DocNum",typeof(long) },{ "DocCategory",typeof(long) },{ "DateCreated",typeof(DateTime) },"Description","FileName" } };
			foreach((long docNum,long docCategory,DateTime dateCreated,string description,string fileName) in rows) {
				table.Rows.Add(docNum,docCategory,dateCreated,description,fileName);
			}
			return table;
		}

		private static DataSet MakeModule(DataTable tableImages,Family family) {
			DataTable tableMembers=new DataTable("Members") { Columns={ { "PatNum",typeof(long) },"LName","FName","MiddleI","Preferred","PatStatus",{ "Guarantor",typeof(long) } } };
			foreach(Patient patient in family.ListPats) {
				tableMembers.Rows.Add(patient.PatNum,patient.LName,patient.FName,patient.MiddleI,patient.Preferred,patient.PatStatus.ToString(),patient.Guarantor);
			}
			return new DataSet { Tables={ MakeImages(tableImages),tableMembers } };
		}

		///<summary>As ControlImages opens a patient, with the line that it writes.</summary>
		private static DataSet ShowModule(long patNum) {
			SecurityLogs.MakeLogEntry(EnumPermType.ImagingModule,patNum,"");
			return MakeModule(Documents.GetTreeListTableForPatient(patNum,PrefC.GetBool(PrefName.ImagingOrderDescending)),Patients.GetFamily(patNum));
		}

		private static DataSet ShowModuleByApi(long patNum) {
			ImagesModuleQuestion imagesModuleQuestion=new ImagesModuleQuestion(patNum);
			ImagesModuleData imagesModuleData=new ImagesModuleData(imagesModuleQuestion,SetupListCalls.Send<JsonObject>(imagesModuleQuestion.MakeCall()).Value!);
			return MakeModule(imagesModuleData.TableImages,imagesModuleData.Family);
		}

		private static DataSet MakeView(IReadOnlyList<Document> listDocuments,IEnumerable<ImageDraw> imageDraws,Func<long,DocumentAdjust?> funcGetAdjust,Func<long,PearlRequest?> funcGetAnalysis) {
			DataTable tableAnalyses=new DataTable("Analyses") { Columns={ { "DocNum",typeof(long) },"Status",{ "DateTSent",typeof(DateTime) },{ "DateTChecked",typeof(DateTime) } } };
			foreach(Document document in listDocuments) {
				PearlRequest? pearlRequest=funcGetAnalysis(document.DocNum);
				if(pearlRequest!=null) {
					tableAnalyses.Rows.Add(document.DocNum,pearlRequest.RequestStatus.ToString(),pearlRequest.DateTSent,pearlRequest.DateTChecked);
				}
			}
			return new DataSet { Tables={ MakeRows("Documents",listDocuments),MakeRows("Drawings",imageDraws.OrderBy(x => x.ImageDrawNum)),MakeRows("Adjustments",listDocuments.Select(x => funcGetAdjust(x.DocNum))),tableAnalyses } };
		}

		private static DataSet ShowDocument(long docNum) {
			return MakeView(new[] { Documents.GetByNum(docNum) },ImageDraws.RefreshForDoc(docNum),DocumentAdjusts.GetForDoc,PearlRequests.GetOneByDocNum);
		}

		private static DataSet ShowMount(long mountNum) {
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mountNum);
			List<Document> listDocuments=Documents.GetDocumentsForMountItems(listMountItems).Where(x => x!=null).OrderBy(x => x.DocNum).ToList();
			DataSet dataSet=MakeView(listDocuments,ImageDraws.RefreshForMount(mountNum),DocumentAdjusts.GetForDoc,PearlRequests.GetOneByDocNum);
			AddMount(dataSet,Mounts.GetByNum(mountNum),listMountItems,MountItemGuides.GetForMountItems(listMountItems.Select(x => x.MountItemNum).ToList()));
			return dataSet;
		}

		private static void AddMount(DataSet dataSet,Mount mount,IEnumerable<MountItem> mountItems,IEnumerable<MountItemGuide> guides) {
			dataSet.Tables.Add(MakeRows("Mount",new[] { mount }));
			dataSet.Tables.Add(MakeRows("Items",mountItems));
			dataSet.Tables.Add(MakeRows("Guides",guides.OrderBy(x => x.MountItemNum)));
		}

		private static DataSet? ShowView(ImageViewData? imageViewData) {
			if(imageViewData==null) {
				return null;
			}
			IReadOnlyList<Document> listDocuments=imageViewData.Mount==null ? imageViewData.ListDocuments
				: imageViewData.GetDocumentsOfItems(imageViewData.ListMountItems).Where(x => x!=null).Select(x => x!).OrderBy(x => x.DocNum).ToList();
			DataSet dataSet=MakeView(listDocuments,imageViewData.ListImageDraws,imageViewData.GetAdjust,imageViewData.GetAnalysis);
			if(imageViewData.Mount!=null) {
				AddMount(dataSet,imageViewData.Mount,imageViewData.ListMountItems,imageViewData.ListGuides);
			}
			return dataSet;
		}
		#endregion What is shown
	}
}
