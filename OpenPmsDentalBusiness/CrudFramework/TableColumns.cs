// API-READS, L1 (docs/specs/api-reads.md, section 3.3): the columns of a table's class, for code that finds them by reflection. A column that a row from the OpenPMS API can be without is a
// property over a private field, so that reading it says so (TableBase.GetIfKnown); here it looks like every other column.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>On the private field that holds a column whose name is a property's (TableBase.GetIfKnown).</summary>
	[AttributeUsage(AttributeTargets.Field,AllowMultiple=false)]
	public sealed class ColumnFieldAttribute : Attribute {
		public string Name { get; }

		public ColumnFieldAttribute(string name) {
			Name=name;
		}
	}

	///<summary>A column was read of a row that came without it. The message names the class and the column, and no value.</summary>
	public sealed class ColumnNotKnownException : InvalidOperationException {
		private static readonly ConcurrentDictionary<string,bool> _dictReaders=new ConcurrentDictionary<string,bool>(StringComparer.Ordinal);
		///<summary>For tests: where the log's lines go instead.</summary>
		public static Action<string>? ActionLogOverride;

		public ColumnNotKnownException(string className,string column,string nameOfRow)
			: base(className+"."+column+(string.IsNullOrEmpty(nameOfRow) ? "" : " of "+nameOfRow)+" is not known here: the OpenPMS API's answer that this row comes from is without it (docs/specs/api-reads.md, section 3.3). What needs it asks for it by itself.")
		{
		}

		///<summary>Into the log, once for each reader: a caller that catches every error would else hide it. Names of the program's own code alone.</summary>
		internal static void NoteReader(string column) {
			string readers=string.Join(" < ",new StackTrace(false).GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType!=null)
				.SkipWhile(x => x!.DeclaringType==typeof(ColumnNotKnownException) || x.DeclaringType==typeof(TableBase) || x.Name.StartsWith("get_",StringComparison.Ordinal))
				.Take(5).Select(x => x!.DeclaringType!.Name+"."+x.Name));
			if(_dictReaders.TryAdd(column+" < "+readers,true)) {
				(ActionLogOverride??Api.ApiLog.Write)("A column that the API's answer is without was read: "+column+" < "+readers);
			}
		}
	}

	public static class TableColumns {
		///<summary>As type.GetFields(): the public fields, and in their places the columns that are properties. The name and the attributes are the column's; the value is read and set past the property, so
		///that a row can be copied and compared as it is.</summary>
		public static FieldInfo[] GetFields(Type type) {
			//One question for both kinds would not give the fields that are inherited in the order of GetFields.
			FieldInfo[] arrayFieldInfos=type.GetFields();
			List<(string before,FieldInfo fieldInfo)> listColumns=new List<(string before,FieldInfo fieldInfo)>();
			string namePublic="";//the public field after which the column stands
			foreach(FieldInfo fieldInfo in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)) {
				if(fieldInfo.IsPublic) {
					namePublic=fieldInfo.Name;
				}
				else if(fieldInfo.GetCustomAttribute<ColumnFieldAttribute>() is ColumnFieldAttribute columnFieldAttribute) {
					listColumns.Add((namePublic,new ColumnFieldInfo(type.GetProperty(columnFieldAttribute.Name,BindingFlags.Instance|BindingFlags.Public)!,fieldInfo)));
				}
			}
			if(listColumns.Count==0) {
				return arrayFieldInfos;
			}
			return listColumns.Where(x => x.before=="").Select(x => x.fieldInfo)
				.Concat(arrayFieldInfos.SelectMany(x => new[] { x }.Concat(listColumns.Where(y => y.before==x.Name).Select(y => y.fieldInfo)))).ToArray();
		}

		///<summary>As type.GetField(name): the column with this name, null when the class has none.</summary>
		public static FieldInfo? GetField(Type type,string name) {
			return type.GetField(name)??GetFields(type).FirstOrDefault(x => x.Name==name);
		}

		///<summary>The private field of a column, seen as the column.</summary>
		private sealed class ColumnFieldInfo : FieldInfo {
			private readonly PropertyInfo _propertyInfo;
			private readonly FieldInfo _fieldInfo;

			public ColumnFieldInfo(PropertyInfo propertyInfo,FieldInfo fieldInfo) {
				_propertyInfo=propertyInfo;
				_fieldInfo=fieldInfo;
			}

			public override string Name => _propertyInfo.Name;
			public override Type FieldType => _fieldInfo.FieldType;
			public override Type? DeclaringType => _fieldInfo.DeclaringType;
			public override Type? ReflectedType => _propertyInfo.ReflectedType;
			public override Module Module => _fieldInfo.Module;
			public override int MetadataToken => _fieldInfo.MetadataToken;
			public override FieldAttributes Attributes => FieldAttributes.Public;
			public override RuntimeFieldHandle FieldHandle => _fieldInfo.FieldHandle;

			public override object? GetValue(object? obj) {
				return _fieldInfo.GetValue(obj);
			}

			public override void SetValue(object? obj,object? value,BindingFlags invokeAttr,Binder? binder,CultureInfo? culture) {
				_fieldInfo.SetValue(obj,value,invokeAttr,binder,culture);
			}

			public override object[] GetCustomAttributes(bool inherit) {
				return _propertyInfo.GetCustomAttributes(inherit);
			}

			public override object[] GetCustomAttributes(Type attributeType,bool inherit) {
				return _propertyInfo.GetCustomAttributes(attributeType,inherit);
			}

			public override bool IsDefined(Type attributeType,bool inherit) {
				return _propertyInfo.IsDefined(attributeType,inherit);
			}

			public override bool Equals(object? obj) {
				return obj is ColumnFieldInfo columnFieldInfo && columnFieldInfo._fieldInfo.Equals(_fieldInfo);
			}

			public override int GetHashCode() {
				return _fieldInfo.GetHashCode();
			}
		}
	}
}
