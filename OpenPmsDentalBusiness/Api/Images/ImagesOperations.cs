// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, section 5): the operations the images area calls, which the server must list all before the area is served, and its
// feature. One area for the whole of images: documents, mounts and captures add theirs here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class ImagesOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/documents";
		public const string FeatureImagesArea="ImagesArea";

		private static readonly ApiOperation[] _arrayOperations=new[] {
			//Files and documents
			ApiOperations.GetDocumentStore,ApiOperations.UploadDocumentFile,ApiOperations.DiscardDocumentFile,ApiOperations.GetDocument,ApiOperations.CreateDocument,
			ApiOperations.UpdateDocument,ApiOperations.DeleteDocument,ApiOperations.PrepareDocumentImage,ApiOperations.AdoptPatientFiles,
			ApiOperations.SignDocument,ApiOperations.ConvertDocumentNote,ApiOperations.SaveImageAdjustments,
			//Mounts, moves, copies
			ApiOperations.GetMountWhole,ApiOperations.CreateMountFromDef,ApiOperations.UpdateMount,ApiOperations.SaveMount,ApiOperations.DeleteMount,ApiOperations.DiscardMount,
			ApiOperations.PlaceMountImage,ApiOperations.TakeImageOutOfMount,ApiOperations.SplitMount,ApiOperations.DropImageIntoMount,ApiOperations.GroupImagesIntoMount,
			ApiOperations.MoveImagesToPatient,ApiOperations.CopyImages,
			//Captures
			ApiOperations.FileCapture,ApiOperations.RetakeMountImage,ApiOperations.SetSlotRotation,ApiOperations.LogCaptureEvent,ApiOperations.LogCaptureDiscarded,
			//Findings of an image analysis
			ApiOperations.GetImageAnalysis,ApiOperations.SaveImageAnalysis,ApiOperations.DeleteImageAnalysis,
			//Drawings
			ApiOperations.GetImageDraw,ApiOperations.CreateImageDraw,ApiOperations.UpdateImageDraw,ApiOperations.DeleteImageDraw,
			//Sheets
			ApiOperations.GetSheetWhole,ApiOperations.SaveSheet,ApiOperations.CreateSheets,ApiOperations.ClearKioskSheets,ApiOperations.DeleteSheet,
			ApiOperations.LogSheetOutput,
			//eForms
			ApiOperations.GetEFormWhole,ApiOperations.SaveEForm,ApiOperations.DeleteEForm,
			//Layouts
			ApiOperations.GetSheetDefWhole,ApiOperations.SaveSheetDef,ApiOperations.DeleteSheetDef,ApiOperations.ConvertUserDashboard,
			ApiOperations.GetEFormDefWhole,ApiOperations.SaveEFormDef,ApiOperations.CreateEFormDefs,ApiOperations.DeleteEFormDef,
			//Chart letters
			ApiOperations.CreateChartLetter,ApiOperations.SaveChartLetterVersion,ApiOperations.RecoverChartLetterEdit,ApiOperations.GetChartLetter,
			ApiOperations.UpdateChartLetter,ApiOperations.DeleteChartLetter,ApiOperations.LogChartLetterMismatch,
			//EOBs
			ApiOperations.GetEobAttach,ApiOperations.AttachEob,ApiOperations.DeleteEobAttach,
			//Screenings
			ApiOperations.GetScreenGroupWhole,ApiOperations.SaveScreenGroup,ApiOperations.DeleteScreenGroup,ApiOperations.GetScreen,ApiOperations.CreateScreen,
			ApiOperations.UpdateScreen,ApiOperations.DeleteScreen,ApiOperations.SaveScreenFromSheet,
			//Database Maintenance
			ApiOperations.RunImagesMaintenanceCheck,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Select(x => x.OperationId).ToArray();
	}
}
