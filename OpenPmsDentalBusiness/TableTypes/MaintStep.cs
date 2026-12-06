// Routine maintenance (docs/specs/routine-maintenance.md): one checklist step of a maintenance item. Fork-only table, not Open Dental schema.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness {
	///<summary>One step of a maintenance item's ordered checklist. Recording a completion lists the steps to tick (maintrecordvalue keeps a copy of
	///each step's text, so the history does not change when a step is edited or deleted).</summary>
	[Serializable]
	public class MaintStep:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long MaintStepNum;
		///<summary>FK to maintitem.MaintItemNum.</summary>
		public long MaintItemNum;
		///<summary>0-based position in the checklist.</summary>
		public int ItemOrder;
		///<summary>The step, for example "Drain and refill the reservoir".</summary>
		public string Description;
		///<summary>The step's reference picture (MAINT-2, docs/specs/routine-maintenance-2.md, section 1): the file name in the item's Steps folder
		///of the images folder (MaintAttachments.GetStepPictureFolder), "" when the step has none.</summary>
		public string ImageFileName;

		///<summary></summary>
		public MaintStep Copy() {
			return (MaintStep)this.MemberwiseClone();
		}
	}
}
