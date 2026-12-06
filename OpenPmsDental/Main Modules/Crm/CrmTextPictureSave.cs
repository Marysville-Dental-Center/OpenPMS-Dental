// CRM-2: a picture received in a text saved to a chart's images (docs/specs/crm.md, 14.18 answer 4), through the program's own images (ImageStore),
// as a photo in the category chosen in the Picture window. The picture came from the OpenPMS API and was checked there (JPEG, PNG or GIF, at most
// 16 MB); it is checked again here before it is stored. The program's log carries no patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	public static class CrmTextPictureSave {
		///<summary>Saves the picture to the chart's images in the category (defNum): "" when saved, else why not. Image Create is checked again.</summary>
		public static string Save(long patNum,long defNum,byte[] arrayBytes,string mediaType) {
			if(!Security.IsAuthorized(EnumPermType.ImageCreate,suppressMessage:true)) {
				return "Saving a picture to the chart needs the permission Image Create.";
			}
			string problem=CommTextPicture.CheckReceived(mediaType,arrayBytes);
			if(problem!="") {
				return problem;
			}
			Patient? patient=Patients.GetPat(patNum);
			if(patient==null) {
				return "The chart was not found.";
			}
			string extension;
			switch(mediaType.ToLowerInvariant()) {
				case "image/jpeg": extension=".jpg"; break;
				case "image/png": extension=".png"; break;
				case "image/gif": extension=".gif"; break;
				default: return "Open PMS cannot save this picture (its type is "+CommFormat.Clean(mediaType,60)+").";
			}
			try {
				ImageStore.Import(arrayBytes,defNum,ImageType.Photo,patient,mediaType,extension);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ApplicationException || ex is NotSupportedException) {
				ApiLog.Write("The CRM could not save a text's picture to a chart's images: "+ex.GetType().Name);
				return "Open PMS could not save the picture to the chart's images: "+ex.Message;
			}
			return "";
		}
	}
}
