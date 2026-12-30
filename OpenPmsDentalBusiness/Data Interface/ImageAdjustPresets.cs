// Imaging adjust tools: the office's own adjust presets (imageadjustpreset).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>The adjust presets the office saved (imageadjustpreset). The built-in presets live in code. Changing them needs
	///EnumPermType.ImageAdjustPresets, which the window checks. Not cached.</summary>
	public class ImageAdjustPresets {
		#region Get Methods
		///<summary>Every preset, hidden ones too, in list order.</summary>
		public static List<ImageAdjustPreset> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ImageAdjustPreset>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-IMAGES
				return Api.Rows.ApiRows.List<ImageAdjustPreset>().OrderBy(x => x.ItemOrder).ThenBy(x => x.ImageAdjustPresetNum).ToList();
			}
			return Crud.ImageAdjustPresetCrud.SelectMany("SELECT * FROM imageadjustpreset ORDER BY ItemOrder,ImageAdjustPresetNum");
		}
		#endregion Get Methods

		#region Modification Methods
		///<summary></summary>
		public static long Insert(ImageAdjustPreset imageAdjustPreset) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				imageAdjustPreset.ImageAdjustPresetNum=Meth.GetLong(MethodBase.GetCurrentMethod(),imageAdjustPreset);
				return imageAdjustPreset.ImageAdjustPresetNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(imageAdjustPreset);
			}
			return Crud.ImageAdjustPresetCrud.Insert(imageAdjustPreset);
		}

		///<summary></summary>
		public static void Update(ImageAdjustPreset imageAdjustPreset,ImageAdjustPreset imageAdjustPresetOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imageAdjustPreset,imageAdjustPresetOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(imageAdjustPreset,imageAdjustPresetOld);
				return;
			}
			Crud.ImageAdjustPresetCrud.Update(imageAdjustPreset);
		}

		///<summary></summary>
		public static void Delete(long imageAdjustPresetNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imageAdjustPresetNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(new ImageAdjustPreset { ImageAdjustPresetNum=imageAdjustPresetNum });
				return;
			}
			Crud.ImageAdjustPresetCrud.Delete(imageAdjustPresetNum);
		}
		#endregion Modification Methods
	}
}
