using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI{ 
	//Jordan is the only one allowed to edit this file.

	///<summary></summary>
	public class GridCell{
		#region Constructors
		///<summary></summary>
		public GridCell(){

		}

		///<summary></summary>
		public GridCell(string myText){
			Text=myText;
		}
		#endregion Constructors

		#region Properties
		///<summary>If YN.Unknown, then the row state is used for bold.  Otherwise, this overrides the row.</summary>
		public YN Bold { get; set; } = YN.Unknown;

		///<summary>The event that should happen if this cell is clicked. Also causes cell to be styled as a "button". For use in GridSelectionMode.One. Unsure if these should be set with = or +=.</summary>
		public EventHandler ClickEvent { get; set; }

		///<summary>Default is Color.Empty.  If any color is set, it will override the row color.</summary>
		public Color ColorText { get; set; } = Color.Empty;

		///<summary>Default is Color.Empty.  If any color is set, it might blend with the background color; still researching behavior.</summary>
		public Color ColorBackG { get; set; } = Color.Empty;

		///<summary></summary>
		public int ComboSelectedIndex { get; set; } = -1;

		///<summary>True if the ClickEvent is not null.</summary>
		public bool IsButton {
			get { return ClickEvent!=null; }
		}

		///<summary>True immediately after the user clicks the cell, forces the grid to repaint with a flattened "pressed" button, or to restore the button color. Used only in GridSelectionMode.One. </summary>
		public bool ButtonIsPressed { get; set; } = false;

		///<summary></summary>
		public string Text { get; set; } = "";

		///<summary>PII-MASK: the text for a file or paper, where nothing is masked. Text, but in a cell that is masked on the screen.</summary>
		public virtual string TextFull {
			get { return Text; }
		}

		///<summary>For a file or paper: TextFull, but its mask where the whole value is not on this computer. A blank would say that there is none.</summary>
		public virtual string TextFile {
			get { return TextFull; }
		}

		///<summary>If YN.Unknown, then the row state is used for underline.  Otherwise, this overrides the row.</summary>
		public YN Underline { get; set; } = YN.Unknown;


		#endregion Properties

		

		

		


	}

	

}






