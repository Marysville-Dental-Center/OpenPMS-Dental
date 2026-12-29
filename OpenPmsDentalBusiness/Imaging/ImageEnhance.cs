using CodeBase;
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The Imaging module's Enhance window (imaging design P3, IMG-P3b): the supplied presets and the brightness/contrast mapping onto a
	///document's windowing (WindowingMin and WindowingMax, 0 to 255, which the module's windowing slider also sets).</summary>
	public static class ImageEnhance {
		///<summary>The supplied presets, in the order shown, before the office's own (imageadjustpreset rows). Not rows: ImageAdjustPresetNum 0.
		///Starting points for reading an image, not diagnostic settings; the office saves its own.</summary>
		public static List<ImageAdjustPreset> GetBuiltInPresets() {
			return new List<ImageAdjustPreset> {
				//Original: the image as taken, brightness/contrast included.
				new ImageAdjustPreset { Description="Original",WindowingMin=0,WindowingMax=255,Gamma=1 },
				//Caries: more contrast and crisper edges, slightly darker mid-greys.
				new ImageAdjustPreset { Description="Caries",WindowingMin=25,WindowingMax=230,Gamma=0.9,Sharpen=40 },
				//Endo: local contrast for canals and apices, a little sharpening and lift.
				new ImageAdjustPreset { Description="Endo",WindowingMin=0,WindowingMax=255,Gamma=1.1,Sharpen=30,IsAutoContrast=true },
				//Perio: lifted mid-greys for the bone level, low noise.
				new ImageAdjustPreset { Description="Perio",WindowingMin=0,WindowingMax=255,Gamma=1.3,Sharpen=20,Smooth=ImageSmooth.Low },
			};
		}

		///<summary>The window for brightness (-100 to 100, positive brighter) and contrast (0 to 100, positive stronger), clamped to 0-255. Brightness
		///moves the window's centre; contrast narrows it, to a quarter of the full range at 100.</summary>
		public static void ToWindowing(int brightness,int contrast,out int windowingMin,out int windowingMax) {
			brightness=Math.Max(-100,Math.Min(100,brightness));
			contrast=Math.Max(0,Math.Min(100,contrast));
			double centre=127.5-brightness*1.275;
			double width=255*Math.Pow(4,-contrast/100.0);
			windowingMin=Math.Max(0,Math.Min(254,(int)Math.Round(centre-width/2)));
			windowingMax=Math.Max(windowingMin+1,Math.Min(255,(int)Math.Round(centre+width/2)));
		}

		///<summary>Brightness and contrast for a window. A window never set (WindowingMax 0) is the full range: 0 and 0. Not every window has an exact
		///pair, because ToWindowing clamps: the nearest is returned.</summary>
		public static void FromWindowing(int windowingMin,int windowingMax,out int brightness,out int contrast) {
			if(windowingMax==0) {
				windowingMin=0;
				windowingMax=255;
			}
			double width=Math.Max(1,windowingMax-windowingMin);
			double centre=(windowingMin+windowingMax)/2.0;
			contrast=Math.Max(0,Math.Min(100,(int)Math.Round(-100*Math.Log(width/255.0)/Math.Log(4))));
			brightness=Math.Max(-100,Math.Min(100,(int)Math.Round((127.5-centre)/1.275)));
		}

		///<summary>Saves an image's window and filters as the Enhance window set them (IMG-P3b): the document's window when it changed (documentOld is
		///the row before), the documentadjust row (a video's trim kept), the security log (ImageEdit, with the old and new values, and
		///SignedImageEdit for a signed image) and, with patFolder, the thumbnail removed so it is made again. Checks Image Edit (and Signed Image
		///Edit for a signed image) again first, without a message: false when the user may not change the image, and nothing is saved. Works
		///without the module's display, so a change still waiting when the display goes away is not lost. Through the OpenPMS API it throws ApiException when the save failed.</summary>
		public static bool Save(Document document,Document documentOld,ImageAdjustSettings settingsOld,ImageAdjustSettings settingsNew,long patNum,
			string patFolder)
		{
			if(document==null || documentOld==null) {
				return false;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEdit(document,suppressMessage:true)) {
				return false;
			}
			settingsNew=settingsNew??new ImageAdjustSettings();
			if(Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: with its line in the security log
				bool isWindowChanged=document.WindowingMin!=documentOld.WindowingMin || document.WindowingMax!=documentOld.WindowingMax;
				if(!Api.ImagesArea.DocumentSaves.Adjust(document.DocNum,isWindowChanged ? ((int,int)?)(document.WindowingMin,document.WindowingMax) : null,
					Describe(settingsOld)==Describe(settingsNew) ? null : settingsNew))
				{
					return false;
				}
				if(!string.IsNullOrEmpty(patFolder)) {
					ImageStore.DeleteThumbnailImage(document,patFolder);
				}
				return true;
			}
			if(document.WindowingMin!=documentOld.WindowingMin || document.WindowingMax!=documentOld.WindowingMax) {
				Documents.Update(document,documentOld);
			}
			DocumentAdjust documentAdjust=DocumentAdjust.FromSettings(document.DocNum,settingsNew);
			DocumentAdjust documentAdjustOld=DocumentAdjusts.GetForDoc(document.DocNum);
			if(documentAdjustOld!=null) {
				documentAdjust.TrimStartMs=documentAdjustOld.TrimStartMs;
				documentAdjust.TrimEndMs=documentAdjustOld.TrimEndMs;
			}
			DocumentAdjusts.Upsert(documentAdjust);
			string logText="Document Edited: "+document.FileName+" enhanced: window "+documentOld.WindowingMin+"-"+documentOld.WindowingMax+" to "
				+document.WindowingMin+"-"+document.WindowingMax+", filters '"+Describe(settingsOld)+"' to '"+Describe(settingsNew)+"'";
			SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,patNum,logText);
			ImageSignaturePermissions.LogSignedImageEdited(document,"enhanced");
			if(!string.IsNullOrEmpty(patFolder)) {
				ImageStore.DeleteThumbnailImage(document,patFolder);
			}
			return true;
		}

		///<summary>BUGS-IMAGES 9: saves the window (brightness and contrast) the module's slider was left at, as Save saves the Enhance window's:
		///Image Edit (and Signed Image Edit for a signed image), only the window's columns, against the row as it is now, and the log line.
		///document: the image as shown. False when nothing was saved: no permission, or the image is gone.</summary>
		public static bool SaveWindow(Document document,string patFolder,Document documentShown=null) {//documentShown: as it is stored, where images are read through the OpenPMS API; null reads it here
			Document documentOld=documentShown??(document==null ? null : Documents.GetByNum(document.DocNum,doReturnNullIfNotFound:true));
			if(documentOld==null) {
				return false;
			}
			if(document.WindowingMin==documentOld.WindowingMin && document.WindowingMax==documentOld.WindowingMax) {
				return true;
			}
			Document documentNew=documentOld.Copy();
			documentNew.WindowingMin=document.WindowingMin;
			documentNew.WindowingMax=document.WindowingMax;
			ImageAdjustSettings imageAdjustSettings=documentShown!=null && Api.ImagesArea.ImagesCalls.IsOn() ? null : DocumentAdjusts.GetForDoc(document.DocNum)?.ToSettings();//the same before and after: only the window is saved
			return Save(documentNew,documentOld,imageAdjustSettings,imageAdjustSettings,documentOld.PatNum,patFolder);
		}

		///<summary>A short description of the filters for the security log, for example "gamma 1.20, sharpen 40, auto contrast"; "none" when
		///neutral.</summary>
		public static string Describe(ImageAdjustSettings settings) {
			if(settings==null || settings.IsNeutral()) {
				return "none";
			}
			List<string> listParts=new List<string>();
			if(settings.HasGamma()) {
				listParts.Add("gamma "+settings.Gamma.ToStringNetFx("0.00",System.Globalization.CultureInfo.InvariantCulture));
			}
			if(settings.Sharpen>0) {
				listParts.Add("sharpen "+settings.Sharpen);
			}
			if(settings.Smooth!=ImageSmooth.Off) {
				listParts.Add("smooth "+settings.Smooth.ToString().ToLowerInvariant());
			}
			if(settings.IsAutoContrast) {
				listParts.Add("auto contrast");
			}
			if(settings.IsInverted) {
				listParts.Add("inverted");
			}
			return string.Join(", ",listParts);
		}
	}
}
