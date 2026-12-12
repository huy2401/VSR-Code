/*
 * Chức năng: THƯ VIỆN CHỨC NĂNG HỖ TRỢ FORM DỮ LIỆU
 * Phiên bản: 2.0
 * Ngày tạo: 01/01/2015		Người tạo: Nguyễn Công Thuận
 * -----------------------------------------------------
 * Ngày sửa: 10/04/2020		Người sửa: Nguyễn Công Thuận
 * Nội dung: Bổ sung các hàm copyArray,isEmpty, sửa đổi các hàm setObjectToForm, setFormToObject
 * -----------------------------------------------------
 */
var CTL_DATA_TYPE = 0;
var CTL_CONTROL_TYPE = 1;
var CTL_COLUMN_NAME = 2;
var CTL_COLUMN_ATR = 3;
var CTL_COLUMN_DEFAULT = 4;
var FormUtil = {
	copyArray: function (ar) {
		return JSON.parse(JSON.stringify(ar));
	}
	, isEmpty: function (value) {
		return typeof value == 'string' && !value.trim() || typeof value == 'undefined' || value === null;
	},
	setEnabled: function (_ena, _dis) {
		for (var i = 0; i < _ena.length; i++) {
			$("#" + _ena[i]).attr('disabled', false);
		}
		for (var i = 0; i < _dis.length; i++) {
			$("#" + _dis[i]).attr('disabled', true);
		}
	},
	setEnabledCtl: function (_containerId, _ena, _dis) {
		var ctl = '';
		if (_containerId)
			ctl = '#' + _containerId + ' ';
		for (var i = 0; i < _ena.length; i++) {
			$(ctl + "#" + _ena[i]).attr('disabled', false);
		}
		for (var i = 0; i < _dis.length; i++) {
			$(ctl + "#" + _dis[i]).attr('disabled', true);
		}
	},

	setEnabledForm: function (_containerId, _prefix, _enable) {
		var _container = null;
		if ((_containerId == null) || (_containerId.length <= 0)) {
			_container = $(document);
		}
		else {
			_container = $('#' + _containerId);
		}
		if ((_container == null) || (_container.length <= 0)) return;
		var ctl_type = ["txt", "cbo", "hid", "chk", "lbl"];//["txt","cbo","hid","chk","lbl"]
		for (var j = 0; j < ctl_type.length; j++) {
			_type = ctl_type[j];
			var ctl_ar = _container.find("input[id^='" + _prefix + _type + "'],textarea[id^='" + _prefix + _type + "'],select[id^='" + _prefix + _type + "'],label[id^='" + _prefix + _type + "']");
			for (var i = 0; i < ctl_ar.length; i++) {
				var ctl = ctl_ar[i];
				$(ctl).attr('disabled', !_enable);
			}
		}

		return true;
	},
	setTitle: function (_name, _title) {
		var _container = $(document);
		var ctl_ar = _container.find("div[data-i18n='" + _name + "'],label[data-i18n='" + _name + "']");
		for (var i = 0; i < ctl_ar.length; i++) {
			var ctl = ctl_ar[i];
			//var fldName=ctl.id.substring(3);
			//console.log('$(ctl[0]).tagName='+$(ctl[0]).tagName);
			if ($(ctl).is('div')) {
				$(ctl).html(_title);
			}
			else if ($(ctl).is('label')) {
				ctl.textContent = _title;
			}
			else {
				//ctl.val("");
				ctl.value = _title;
			}

		}
	},
	selectFirstItem: function (_containerId, _ctlId,_opt) {
		var _ctnId='';
		if(_containerId) {
			_ctnId='#'+_containerId+' ';
		}
		var _inner='';
		if(_opt) _inner='_'+_opt;
		$(_ctnId+'#'+_ctlId+_inner+' a[action=item-select]:first-child').trigger('click');
	},
	clearForm: function (_containerId, _prefix) {
		console.log('clearForm=' + _containerId);
		var _container = null;
		if ((_containerId == null) || (_containerId.length <= 0)) {
			_container = $(document);
		}
		else {
			_container = $('#' + _containerId);
		}
		if ((_container == null) || (_container.length <= 0)) return;
		var ctl_type = ["txt", "cbo", "hid", "chk", "lbl","cbt"];//["txt","cbo","hid","chk","lbl"]
		for (var j = 0; j < ctl_type.length; j++) {
			_type = ctl_type[j];
			var ctl_ar = _container.find("input[id^='" + _prefix + _type + "'],textarea[id^='" + _prefix + _type + "'],select[id^='" + _prefix + _type + "'],label[id^='" + _prefix + _type + "'],div[id^='" + _prefix + _type + "'],span[id^='" + _prefix + _type + "']");

			for (var i = 0; i < ctl_ar.length; i++) {
				var ctl = ctl_ar[i];
				var fldName = ctl.id.substring(3);
				//console.log('fldName='+fldName);
				if (ctl) {
					if (_type == 'chk') {
						ctl.checked = false;
					}
					else if (_type == 'lbl') {
						ctl.textContent = '';
					}
					else if (_type == 'cbo') {
						$(ctl).find('option:eq(0)').prop('selected', true);
					}
					else if (_type == 'cbt') {
						if ($(ctl).attr("reffld")) {
							var _fd = $(ctl).attr("reffld");
							var _ctlId=$(ctl).attr("id");
							$('#'+_ctlId+'_inner a[action=item-select]:first-child').trigger('click');
						}
					}
					else {
						//ctl.val("");
						ctl.value = "";
					}
				}
			}
		}

		return true;
	},
	unescape: function (strIn) {
		var strVal = strIn.toString();
		strVal = strVal.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&').replace(/&quot;/g, '"').replace(/''/g, "'");
		strVal = strVal.replace(/&LT;/g, '<').replace(/&GT;/g, '>').replace(/&AMP;/g, '&').replace(/&QUOT;/g, '"').replace(/&#36;/g, '$');//
		return strVal;
	},
	unescapeNotQuote: function (strIn) {
		var strVal = strIn.toString();
		strVal = strVal.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&');
		strVal = strVal.replace(/&LT;/g, '<').replace(/&GT;/g, '>').replace(/&AMP;/g, '&').replace(/&#36;/g, '$');//
		return strVal;
	},
	unescape2: function (strIn) {
		var strVal = strIn.toString();
		strVal = strVal.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&').replace(/&quot;/g, '"');
		strVal = strVal.replace(/&LT;/g, '<').replace(/&GT;/g, '>').replace(/&AMP;/g, '&').replace(/&QUOT;/g, '"').replace(/&#36;/g, '$').replace(/&#37;/g, '\'');//
		return strVal;
	},
	unescape3: function (strIn) {
		let strVal = strIn.toString();
		let previous;
		do {
			previous = strVal; // Lưu trạng thái trước đó
			strVal = strVal.replace(/&lt;/g, '<')
				.replace(/&gt;/g, '>')
				.replace(/&amp;/g, '&')
				.replace(/&quot;/g, '"');
		} while (previous !== strVal); // Lặp lại nếu chuỗi còn thay đổi
		return strVal;
	},
	escape: function (strIn) {
//		console.log('strIn='+strIn);
		var strVal = strIn.trim();
		strVal = strVal.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/\$/g, '&#36;').replace(/'/g, "''");//
		//console.log('escape strIn='+strVal);
		return strVal;
	},
	escape2: function (strIn) {
//		console.log('strIn='+strIn);
		var strVal = strIn.trim();
		strVal = strVal.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/\$/g, '&#36;').replace(/'/g,'&#37;');//
		//console.log('escape strIn='+strVal);
		return strVal;
	},
	encodeBase64: function (strIn) {
		const strVal = strIn.trim();
		const bytes = new TextEncoder().encode(strVal);
		const binString = Array.from(bytes, (byte) => String.fromCodePoint(byte)).join("");
		return btoa(binString);
	},
	decodeBase64: function (strIn) {
		var strVal = strIn.trim();
		const binString = atob(strVal);
		const bytes = Uint8Array.from(binString, (m) => m.codePointAt(0));
		return new TextDecoder().decode(bytes);
	},
	setObjectToForm: function (_containerId, _prefix, objData) {
		//console.log('setObjectToForm._container='+_containerId);
		if (objData == null) objData = new Object();
		var _container = null;
		if ((_containerId == null) || (_containerId.length <= 0)) {

			_container = $(document);
		}
		else {
			//console.log('setObjectToForm._container='+_containerId);
			_container = $('#' + _containerId);
		}
		if ((_container == null) || (_container.length <= 0)) return;
		var ctl_type = ["txt", "cbo", "hid", "chk", "lbl", "rad", "mul", "div","cbt", "view"];
		console.log("🧩 setObjectToForm running types:", ctl_type);
		for (var j = 0; j < ctl_type.length; j++) {
			_type = ctl_type[j];
			var ctl_ar = [];

			ctl_ar = _container.find("input[id^='" + _prefix + _type + "'],textarea[id^='" + _prefix + _type + "'],select[id^='" + _prefix + _type + "'],label[id^='" + _prefix + _type + "'],div[id^='" + _prefix + _type + "'],span[id^='" + _prefix + _type + "'], p[id^='" + _prefix + _type + "']");
			//console.log("setObjectToForm=" + _prefix + _type + ' ctl_ar.length=' + ctl_ar.length);
			for (var i = 0; i < ctl_ar.length; i++) {
				var ctl = ctl_ar[i];
				var fldName = ctl.id.substring((_prefix + _type).length);
				//console.log('fldName=' + fldName + ';type=' + _type);
				if (objData[fldName.toUpperCase()] != null) {
					if (_type == 'chk') {
						var _base = $(ctl).attr("chkval");
						console.log('_base=' + _base);
						if (_base == undefined) {
							_base = 1;
						}
						else {
							_base = parseInt(_base);
						}

						if (objData[fldName.toUpperCase()] == _base) {
							ctl.checked = true;
						}
						else {
							ctl.checked = false;
						}
					}
					else if (_type == 'lbl') {
						ctl.textContent = this.unescape(objData[fldName.toUpperCase()]);
					}
					else if (_type == 'div') {
						$(ctl).html(this.unescape(objData[fldName.toUpperCase()]));
					}
					else if (_type == 'view') {
						var _val = this.unescape(objData[fldName.toUpperCase()] || '');
						$(ctl).text(_val);
					}
					else if (_type == 'mul') {
						var _pid = objData[fldName.toUpperCase()];
						var val_ar = _pid.split(",");
						$(ctl).val(val_ar);
					}
					else if (_type == 'cbo') {
						ctl.value = objData[fldName.toUpperCase()];
						$(ctl).trigger("change");
					}
					else if (_type == 'rad') {		
						if(ctl.value == objData[fldName.toUpperCase()]){
							ctl.checked = true;
						}
						else {
							ctl.checked = false;
						}
					}
					else if (_type == 'cbt') {
						ctl.value = objData[fldName.toUpperCase()];
						if ($(ctl).attr("reffld")) {
							var _fd = $(ctl).attr("reffld");
							$(ctl).attr("val", objData[_fd]);
							//$('#txtGROUP_NAME').data("comboTree").setValue(122);
							var cboCtl=$(ctl).data("comboTree");
							cboCtl.setValue(objData[_fd]);
							_val = this.unescape(_val);
						}
					}
					else {
						//var strVal=objData[fldName.toUpperCase()];
						//strVal=strVal.replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&amp;/g,'&');
						//strVal=strVal.replace(/&LT;/g,'<').replace(/&GT;/g,'>').replace(/&AMP;/g,'&');
						//ctl.value = strVal;
						var _val = objData[fldName.toUpperCase()];
						if ($(ctl).attr("dateformat")) {
							var _fmt = $(ctl).attr("dateformat");
							if (_fmt) {
								_val = moment(_val, _fmt).format("DD/MM/YYYY");
							}
						}
						else if ($(ctl).attr("reffld")) {
							var _fd = $(ctl).attr("reffld");
							$(ctl).attr("val", objData[_fd]);
							//$('#txtGROUP_NAME').data("comboTree").setValue(122);
							_val = this.unescape(_val);
						}
						else {
							_val = this.unescape(_val);
						}
						ctl.value = _val;
						//moment(_obj[_self.dateList[i1].name], _self.dateList[i1].format).format("DD/MM/YYYY");
						//if(_type=='cbo')
						//$(ctl).trigger("change");

					}
					//console.log($(ctl).attr("id")+".exttype="+$(ctl).attr("exttype"));
					if ($(ctl).attr("exttype") == 'cbg') {
						//console.log($(ctl).attr("id")+".exttype="+$(ctl).attr("exttype")+" objData="+objData[fldName.toUpperCase()]);
						var _data = objData[fldName.toUpperCase()];
						if (_data != undefined && _data != null && _data != '')
							$(ctl).combogrid("setValue", objData[fldName.toUpperCase()]);
					}
				}
			}
		}

		return true;
	},

	setFormToObject: function (_containerId, _prefix, objData, _esc) {
		if (objData == null) objData = new Object();
		var _container = null;
		if ((_containerId == null) || (_containerId.length <= 0)) {
			_container = $(document);
		}
		else {
			_container = $('#' + _containerId);
		}


		if ((_container == null) || (_container.length <= 0)) return;
		var ctl_type = ["txt", "cbo", "hid", "chk", "rad", "mul", "dtp","cbt"];
		for (var j = 0; j < ctl_type.length; j++) {
			_type = ctl_type[j];
			var ctl_ar = [];
			ctl_ar = _container.find("input[id^='" + _prefix + _type + "'],textarea[id^='" + _prefix + _type + "'],select[id^='" + _prefix + _type + "'],label[id^='" + _prefix + _type + "']");

			for (var i = 0; i < ctl_ar.length; i++) {
				var ctl = ctl_ar[i];
				var fldName = ctl.id.substring((_prefix + _type).length);
				//console.log('fldName='+fldName);
				if (_type == 'chk') {
					var _base = $(ctl).attr("chkval");
					if (_base == undefined) {
						_base = 1;
					}
					else {
						_base = parseInt(_base);
					}
					objData[fldName.toUpperCase()] = '' + ($(ctl).is(":checked") ? _base : (_base - 1));
				}
				else if (_type == 'rad') {
					if($($.find("[name='" + ctl.name + "']:checked")[0]).attr('value') != undefined){
						objData[fldName.toUpperCase()] = $($.find("[name='" + ctl.name + "']:checked")[0]).attr('value');//$.find("[name='" + ctl.name + "']:checked")[0].value;
					}
				}
				else if (_type == 'cbo') {
					objData[fldName.toUpperCase()] = $(ctl).val();
					if ($(ctl).attr("reffld")) {
						var reffld = $(ctl).attr("reffld");
						objData[reffld.toUpperCase()] = $(ctl).find("option:selected").text().trim();
					}
				}
				else if (_type == 'mul') {
					var _pid = '';
					var val_ar = [];
					$('#' + ctl.id + ' :selected').each(function (i, sel) {
						val_ar.push($(sel).val());
					});
					_pid = val_ar.join(",");
					objData[fldName.toUpperCase()] = _pid;
				}
				else if (_type == 'cbt') {
					objData[fldName.toUpperCase()] = $(ctl).val();
					if ($(ctl).attr("reffld")) {
						var reffld = $(ctl).attr("reffld");
						objData[reffld.toUpperCase()] = $(ctl).attr("val").trim();
					}
				}
				else {
					//console.log('ctl.id='+ctl.id);
					var strVal = $(ctl).val().trim();
					//strVal=strVal.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
					strVal = strVal.replace(new RegExp('<script>', 'g'),'');
					strVal = strVal.replace(new RegExp('</script>', 'g'),'');
					strVal = strVal.replace(new RegExp('<SCRIPT>', 'g'),'');
					strVal = strVal.replace(new RegExp('</SCRIPT>', 'g'),'');
					if (!_esc) strVal = this.escape(strVal);
					objData[fldName.toUpperCase()] = strVal;
					if ($(ctl).attr("reffld") && $(ctl).attr("val")) {
						var reffld = $(ctl).attr("reffld");
						objData[reffld.toUpperCase()] = $(ctl).attr("val").trim();
					}
					else if ($(ctl).attr("dateformat")) {
						var _fmt = $(ctl).attr("dateformat");
						var _val = $(ctl).val();
						if (_fmt) {
							_val = moment(_val, "DD/MM/YYYY").format(_fmt)
						}
						objData[fldName.toUpperCase()] = _val;//$(ctl).attr("val").trim();

					}
				}

			}
		}
	},
	setFormToObject_ex: function (_containerId, _prefix, arrData, _esc) {
		if (arrData == null) arrData =[];
		
		var _container = null;
		if ((_containerId == null) || (_containerId.length <= 0)) {
			_container = $(document);
		}
		else {
			_container = $('#' + _containerId);
		}


		if ((_container == null) || (_container.length <= 0)) return;
		var ctl_type = ["txt", "cbo", "hid", "chk", "rad", "mul", "dtp","cbt"];
		for (var j = 0; j < ctl_type.length; j++) {
			_type = ctl_type[j];
			var ctl_ar = [];
			ctl_ar = _container.find("input[id^='" + _prefix + _type + "'],textarea[id^='" + _prefix + _type + "'],select[id^='" + _prefix + _type + "'],label[id^='" + _prefix + _type + "']");

			for (var i = 0; i < ctl_ar.length; i++) {
				var ctl = ctl_ar[i];
				var fldName = ctl.id.substring((_prefix + _type).length);
				var objData = new Object();
				objData.tp = "["+$(ctl).attr("dbtype")+"]";
				objData.fd = fldName.toUpperCase();
				objData.vl ="";
				//console.log('fldName='+fldName);
				if (_type == 'chk') {
					var _base = $(ctl).attr("chkval");
					if (_base == undefined) {
						_base = 1;
					}
					else {
						_base = parseInt(_base);
					}
					
					objData.vl = '' + ($(ctl).is(":checked") ? _base : (_base - 1));
				}
				else if (_type == 'rad') {
					objData.vl = $($.find("[name='" + ctl.name + "']:checked")[0]).attr('value');//$.find("[name='" + ctl.name + "']:checked")[0].value;
				}
				else if (_type == 'cbo') {
					objData.vl = $(ctl).val();
					if ($(ctl).attr("reffld")) {
						var reffld = $(ctl).attr("reffld");
						objData.fd = reffld.toUpperCase();
						objData.vl = $(ctl).find("option:selected").text().trim();
					}
				}
				else if (_type == 'mul') {
					var _pid = '';
					var val_ar = [];
					$('#' + ctl.id + ' :selected').each(function (i, sel) {
						val_ar.push($(sel).val());
					});
					_pid = val_ar.join(",");
					objData.vl = _pid;
				}
				else if (_type == 'cbt') {
					objData.vl = $(ctl).val();
					if ($(ctl).attr("reffld")) {
						var reffld = $(ctl).attr("reffld");
						objData.fd = reffld.toUpperCase();
						objData.vl = $(ctl).attr("val").trim();
					}
				}
				else {
					//console.log('ctl.id='+ctl.id);
					var strVal = $(ctl).val().trim();
					//strVal=strVal.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
					strVal = strVal.replace(new RegExp('<script>', 'g'),'');
					strVal = strVal.replace(new RegExp('</script>', 'g'),'');
					strVal = strVal.replace(new RegExp('<SCRIPT>', 'g'),'');
					strVal = strVal.replace(new RegExp('</SCRIPT>', 'g'),'');
					if (!_esc) strVal = this.escape(strVal);
					objData.vl = strVal;
					if ($(ctl).attr("reffld") && $(ctl).attr("val")) {
						var reffld = $(ctl).attr("reffld");
						objData.fd = reffld.toUpperCase();
						objData.vl = $(ctl).attr("val").trim();
					}
					else if ($(ctl).attr("dateformat")) {
						var _fmt = $(ctl).attr("dateformat");
						var _val = $(ctl).val();
						if(_val != ''){
							if (_fmt) {
								_val = moment(_val, "DD/MM/YYYY").format(_fmt)
							}
							objData.vl = _val;//$(ctl).attr("val").trim();
						}
					}
				}
				if(objData.tp=="[I]"&&objData.vl=="") objData.vl = 0;
				if(objData.vl){
					var check = false;
					arrData.forEach(function(data, index) {
						if(data.fd==objData.fd) {
							check = true;
						}
					});
					
					if(check==false){
						arrData.push(objData);
					}
				}
				
			}
		}
	},
	rebuildObject: function (_fields, obj) {
		var COL_SM = 0, COL_XS = 1, CTL_TYPE = 2, CTL_NAME = 3;
		var CTL_DESC = 4, DATA_TYPE = 5, SQL_ID = 6, VAL_RULE = 7;
		_fields = _opts._fields;
		var _obj = {};

		for (i1 = 0; i1 < _fields.length; i1++) {
			var _cols = _fields[i1];
			for (i2 = 0; i2 < _cols.length; i2++) {
				var col = _cols.split(",");
				_obj.name = col[CTL_NAME];
				_obj.type = col[CTL_TYPE];
				_obj.value = obj[col[CTL_NAME]];
			}
		}
		return _obj;
	},
	excecuteInsertOrUpdate: function (actionMode, tableName, columnDef, keyField, objData, _par) {
		if (_par == undefined) _par = [];
		var r_sql = '';
		var arr_sql = [];
		console.log('excecuteInsertOrUpdateData=' + actionMode);
		var sql_p1 = [];
		var sql_p2 = [];
		if (actionMode == 'I' || actionMode == 'NEW') {
			if (keyField != '') {
				sql_p1.push(keyField);
				sql_p2.push(tableName + '_SEQ.nextval');
			}
			for (var i = 0; i < columnDef.length; i++) {
				fieldName = columnDef[i][CTL_COLUMN_NAME];
				dataType = columnDef[i][CTL_DATA_TYPE];
				fieldEditMode = columnDef[i][CTL_COLUMN_ATR];
				if (fieldName != keyField && fieldEditMode != 'R') {
					if (objData[fieldName] == null || typeof objData[fieldName] == 'undefined') {
						sql_p1.push(fieldName);
						if (dataType.startsWith('[S') || dataType.startsWith("'[S")) {
							sql_p2.push(dataType);
						}
						else {
							sql_p2.push('NULL');
						}
					}
					else {
						sql_p1.push(fieldName);
						var fieldValue = objData[fieldName].toString().trim();
						if (dataType == 'N') {
							if (fieldValue == '') fieldValue = 0;
							sql_p2.push(fieldValue);
						} else {
							fieldValue = fieldValue.replace(/\'/g, "''");
							if (dataType == 'S') sql_p2.push("'" + fieldValue + "'");
							else if (dataType == 'D') sql_p2.push("TO_DATE('" + fieldValue + "','dd/mm/yyyy')");
							else if (dataType == 'DT') sql_p2.push("TO_DATE('" + fieldValue + "','dd/mm/yyyy hh24:mi:ss')");
							else if (dataType == 'T') sql_p2.push("TO_DATE('" + fieldValue + "','hh24:mi:ss')");
							else if (dataType == 'SD') sql_p2.push('sysdate');
							else if (dataType.startsWith('[S') || dataType.startsWith("'[S")) {
								sql_p2.push(dataType);
							}
						}
					}
				}
			}
			arr_sql[0] = sql_p1.join(",");
			arr_sql[1] = sql_p2.join(",");
			r_sql = 'insert into ' + tableName + '(' + arr_sql[0] + ') values(' + arr_sql[1] + ')';
		} else if (actionMode == 'U' || actionMode == 'EDIT') {
			sql_p1 = [];
			console.log('actionMode=' + actionMode + ' columnDef.length=' + columnDef.length);

			for (var i = 0; i < columnDef.length; i++) {
				fieldName = columnDef[i][CTL_COLUMN_NAME];
				dataType = columnDef[i][CTL_DATA_TYPE];
				fieldEditMode = columnDef[i][CTL_COLUMN_ATR];
				if (fieldName != keyField && fieldEditMode != 'R') {
					if (objData[fieldName] == null || typeof objData[fieldName] == 'undefined') {
						if (dataType.startsWith('[S') || dataType.startsWith("'[S")) {
							sql_p1.push(fieldName + '=' + dataType);
						}
						else {
							sql_p1.push(fieldName + '=NULL');
						}

					}
					else {
						var fieldValue = objData[fieldName].toString().trim();
						if (dataType == 'N') {
							if (fieldValue == '') fieldValue = 0;
							sql_p2.push(fieldValue);
						}
						else {
							fieldValue = fieldValue.replace(/\'/g, "''");
							if (dataType == 'S') fieldValue = "'" + fieldValue + "'";
							else if (dataType == 'D') fieldValue = "TO_DATE('" + fieldValue + "','dd/mm/yyyy')";
							else if (dataType == 'DT') fieldValue = "TO_DATE('" + fieldValue + "','dd/mm/yyyy hh24:mi:ss')";
							else if (dataType == 'T') fieldValue = "TO_DATE('" + fieldValue + "','hh24:mi:ss')";
							else if (dataType == 'SD') fieldValue = "sysdate";
							else if (dataType.startsWith("[S") || dataType.startsWith("'[S")) {
								fieldValue = dataType;
							}
						}
						sql_p1.push(fieldName + "=" + fieldValue);
					}
				}
			}
			if (sql_p1.length > 0) {
				arr_sql[0] = sql_p1.join(",");
				arr_sql[1] = keyField + " = " + objData[keyField];
				r_sql = 'update  ' + tableName + ' set ' + arr_sql[0] + ' where ' + arr_sql[1];
			}
			else {
				r_sql = '';
			}
		}
		console.log('r_sql=' + r_sql);
		var id = null;
		if (r_sql != '') {
			if (keyField != '')
				id = jsonrpc.AjaxJson.ajaxExecuteUpdateEx(r_sql, _par, keyField);
			else
				id = jsonrpc.AjaxJson.execute(r_sql, _par);
		}
		return id;
		//return r_sql;
	}
};


//------------------------------------------------------------------------------------------------------------------------
DynFormMgr = function (ctlId, _opt) {
	var _self = this;
	this.ctlId = ctlId;
	this.dateList = [];
	var sql_par = {
		sqlType: "",
		tbl: "",
		fld: [],
		flt: []
	};
	var _treeMgr = new TreeMgr();
	if (_opt) this._opts = _opt;
	this.formCode = this._opts.formCode;
	tbl_key = this._opts[_self.formCode]._tableKey.split(',');
	this._tblName = tbl_key[0];
	this._keyFld = tbl_key[1];

	this.formatter = [];
	this._gridEvent;
	this.setFormatter = function (_name, _opt) {
		console.log('setFormatter _name=' + _name + ' _opt=' + _opt.toString());
		this.formatter[_name] = _opt;
		//console.log('setFormatter='+JSON.stringify(this.formatter));
	}
	this.setGridEvent = function(_event){
		this._gridEvent = _event;
	}

	//-------- filter ------------------------------------------------------------------------------------------------

	this.loadFilter = function () {
		var FLT_CTYPE = 0;
		var FLT_FLD = 1;
		var FLT_DTYPE = 2;
		var FLT_SQL = 3;
		var FLT_PARENT = 4;
		var FLT_ISPARAM = 5;
		var FLT_RELOAD = 6;
		var FLT_SELVAL = 7;
		var FLT_DFLTEXT = 8;
		var _self = this;
		var _opt = _self._opts[_self.formCode];
		var _filterId = _opt._filterId;
		if (_opt._filter&&_opt._filter.length > 0) {
			var _html = '';
			for (var i = 0; i < _opt._filter.length; i++) {
				var itm = _opt._filter[i];
				var ctrId = itm[FLT_CTYPE] + itm[FLT_FLD] + "_filter";
				var ctrType = itm[FLT_CTYPE];
				var ctrSql = _opt._filter[i][FLT_SQL];
				if (ctrType == 'cbo') {
					_html += '<select class="form-control" id="' + ctrId + '" title=""></select>';
				}
			}
			$('#' + _filterId).html(_html);

			for (var i = 0; i < _opt._filter.length; i++) {
				var itm = _opt._filter[i];
				var ctrId = itm[FLT_CTYPE] + itm[FLT_FLD] + "_filter";
				var ctrSql = _opt._filter[i][FLT_SQL];
				var ctrParentId = _opt._filter[i][FLT_PARENT];
				var ctlFilter = _opt._filter[i][FLT_ISPARAM];

				if (_opt._filter[i][FLT_PARENT] == '') {
					var _sql = ctrSql;
					//_sql=setSysParam(_sql);
					var sql_par = [];
					//sql_par=setSysParam(sql_par);
					//comboid,sql,sqlPar,rowSel,defOpt,sqlType,cache,callback,extOpt
					ComboUtil.getComboTag(ctrId, _sql, sql_par, "", {}, 'sql', false, function () {
						ComboUtil.selectFirstOption(ctrId);
					});
				}
				else {
					$('#' + ctrParentId).unbind();
					$('#' + ctrParentId).bind('click', { parentId: ctrParentId, controlId: ctrId, controlSql: ctrSql }, function (e) {
						var _ctrParentId = e.data.parentId;
						var _ctrId = e.data.controlId;
						var _ctrSql = e.data.controlSql;
						//alert('_ctrParentId='+_ctrParentId+' _ctrId='+_ctrId);
						var _pid = $(this).val();
						console.log('id=' + $(this).attr("id") + ' pid=' + _pid);
						if (_pid > 0) {
							//var _sql=replaceAll(_ctrSql,'[F0]',_pid);
							var _sql = _ctrSql;
							var sql_par = [];
							sql_par.push({ "name": "[F0]", "value": _pid });
							//_sql=setSysParam(_sql);
							sql_par = setSysParam(sql_par);
							console.log('sql_par=' + JSON.stringify(sql_par));
							ComboUtil.getComboTag(_ctrId, _sql, sql_par, "", {}, 'sql', false, function () {
								ComboUtil.selectFirstOption(ctrId);
							});
						}
					});
				}
				if (ctlFilter == 'Y') {
					console.log('ctrId_click=' + ctrId);
					$('#' + ctrId).bind('change', { controlId: ctrId }, function (e) {
						var _id = $('#' + e.data.controlId).val();
						console.log('ctrId_clicked=' + e.data.controlId + ' _id=' + _id);
						if (_id > 0) {
							//loadTree(_leftTree);
							_self.loadGrid();
						}
					});
				}
			}
		}

	}
	this.getFilterParam = function () {
		console.log('.getFilterParam=');
		var FLT_CTYPE = 0;
		var FLT_FLD = 1;
		var FLT_DTYPE = 2;
		var FLT_SQL = 3;
		var FLT_PARENT = 4;
		var FLT_ISPARAM = 5;
		var FLT_RELOAD = 6;
		var FLT_SELVAL = 7;
		var FLT_DFLTEXT = 8;
		//["cbo","FN9","[I]","CMS006_007", "", "Y","Y","",""]
		var _self = this;
		var _opt = _self._opts[_self.formCode];
		var _filterId = _opt.filterId;
		console.log('_opt._filterDefault=' + JSON.stringify(_opt._filterDefault));
		var fd_par = FormUtil.copyArray(_opt._filterDefault).slice();
		var f_par = [];
		for (var i1 = 0; i1 < fd_par.length; i1++) {
			f_par.push({ "name": fd_par[i1].fd, "type": fd_par[i1].tp, "value": fd_par[i1].vl });
		}
		//alert('loadGridData _id='+_id);
		var enoughParam = true;
		for (var i = 0; i < _opt._filter.length; i++) {
			var itm = _opt._filter[i];

			var ctrId = itm[FLT_CTYPE] + itm[FLT_FLD] + "_filter";
			var ctrSql = _opt._filter[i][FLT_SQL];
			var ctrParentId = _opt._filter[i][FLT_PARENT];
			var ctlFilter = _opt._filter[i][FLT_ISPARAM];
			//var ctlFilter=_opt._filter[i][FLT_ISPARAM];
			if (_opt._filter[i][FLT_SQL] != '') {

				if (ctlFilter == 'Y') {
					var _pid = $('#' + ctrId).val();
					//console.log(ctrId+'.value='+_pid);
					if (_pid != '' && _pid != 0) {
						//lookup_sql = replaceAll(lookup_sql,"[F"+i+"]",_pid);
						f_par.push({ "name": itm[FLT_FLD], "type": itm[FLT_DTYPE], "value": _pid });
					}
					else {
						//console.log(ctrId +' ?='+_pid);
						enoughParam = false;
					}
				}
			}
			else {
				if (ctlFilter == 'Y') {
					var _pid = $('#' + ctrId).val();
					console.log(ctrId + '.value=' + _pid);
					if (_pid != '') {
						//lookup_sql = replaceAll(lookup_sql,"[F"+i+"]",_pid);
						//f_par.push({"name":"[F"+i+"]","value":""+_pid});
						f_par.push({ "name": itm[FLT_FLD], "type": itm[FLT_DTYPE], "value": _pid });
					}
					else {
						//f_par.push({"name":"[F"+i+"]","value":""+_pid});
						f_par.push({ "name": itm[FLT_FLD], "type": itm[FLT_DTYPE], "value": _pid });
						//enoughParam=false;
					}
				}
			}
		}
		if (enoughParam) {
			return f_par;
		}
		else {
			return null;
		}
	}
	//---------------------------------------------------------------------------------------------------------------
	this.buildJson = function (_type, _obj) {
		//s={"fld":["FC1","FC2"],"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		//u={"fld":[{"fd":"FC1","tp":"[S]","vl":"1"}],"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		//i={"fld":[{"fd":"FC1","tp":"[S]","vl":"1"}],"tbl":"table"}
		//d={"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		var _self = this;
		var _opt = _self._opts[_self.formCode];
		var COL_LABEL = 0, COL_INFO = 1, CTL_TYPE = 2, CTL_NAME = 3;
		var CTL_DESC = 4, DATA_TYPE = 5, SQL_ID = 6, VAL_RULE = 7;
		var rt = {};
		var _fields = _opt._fields;

		if (_type == 's') {

			var fld = [];
			for (i1 = 0; i1 < _fields.length; i1++) {
				var _cols = _fields[i1];
				for (i2 = 0; i2 < _cols.length; i2++) {
					var col = _cols[i2].split(",");
					fld.push(col[CTL_NAME]);
				}
			}
			rt.flt = FormUtil.copyArray(_opt._filterDefault);
			rt.flt.push({ "fd": _self._keyFld, "tp": "[I]", "op": "=", "vl": "" + _obj[_self._keyFld] });
			rt.fld = fld;
		}
		else if (_type == 'd') {
			rt.flt = FormUtil.copyArray(_opt._filterDefault);
			rt.flt.push({ "fd": _self._keyFld, "tp": "[I]", "op": "=", "vl": "" + _obj[_self._keyFld] });
		}

		if (_type == 'i' || _type == 'u') {
			var _fld = [];
			for (i1 = 0; i1 < _fields.length; i1++) {
				var _cols = _fields[i1];
				for (i2 = 0; i2 < _cols.length; i2++) {
					var col = _cols[i2].split(",");
					var fld = {
						fd: col[CTL_NAME],
						tp: col[DATA_TYPE],
						vl: _obj[col[CTL_NAME]]
					}
					_fld.push(fld);
				}

			}

			if (_type == 'u') {
				rt.flt = FormUtil.copyArray(_opt._filterDefault);
				rt.flt.push({ "fd": _self._keyFld, "tp": "[I]", "op": "=", "vl": "" + _obj[_self._keyFld] });
			} else {
				_fld.push({
					fd: _self._keyFld,
					tp: "[A]",
					vl: 0

				});
			}
			rt.fld = _fld;
		}
		rt.tbl = _self._tblName;
		rt.sqlType = _type;
		return rt;
	}
	this.buildForm = function (_code) {
		var _self = this;
		if (_code) _self.formCode = _code;
		console.log('buildForm _code=' + _code);
		var _opt = _self._opts[_self.formCode];
		if (_opt._filter&&_opt._filter.length > 0) {
			_self.loadFilter();
		}
		//console.log('buildForm _opt='+JSON.stringify(_opt));
		var COL_LABEL = 0, COL_INFO = 1, CTL_TYPE = 2, CTL_NAME = 3;
		var CTL_DESC = 4, DATA_TYPE = 5, SQL_ID = 6, VAL_RULE = 7;
		//_fields:[["2,4,txt,NAME,Tên,S,,required|integer","2,4,txt,NAME,Tên,S,T001.S01,required|integer"]];
		_fields = _opt._fields;
		//console.log('buildForm _fields='+JSON.stringify(_fields));
		var _html = '<form>';
		var cboList = [];

		for (i1 = 0; i1 < _fields.length; i1++) {
			var _cols = _fields[i1];
			_html += '<div class="form-group row">';
			//_html += '<div class="info-row -inline">';
			for (i2 = 0; i2 < _cols.length; i2++) {
				console.log('buildForm _cols[i2]=' + _cols[i2]);
				var col = _cols[i2].split(",");

				_html += '<div class="col-sm-' + col[COL_LABEL] + '" >';
				if (col[CTL_TYPE] != 'hid') {
					_html += '<label>' + col[CTL_DESC] + '</label>';
				}
				//_html += '<div class="col-md-' + col[COL_INFO] + '">';
				//_html += '<div class="value">';
				if (col[CTL_TYPE] == 'txt') {
					_html += '<input class="form-control " placeholder="Nhập ' + col[CTL_DESC] + '" id="txt' + col[CTL_NAME] + '" name="txt' + col[CTL_NAME] + '" valrule="' + col[CTL_DESC] + ',' + col[VAL_RULE] + '" title="">';
				}
				else if (col[CTL_TYPE] == 'are') {
					_html += '<textarea id="txt' + col[CTL_NAME] + '" name="txt' + col[CTL_NAME] + '" cols="100" rows="4" class="form-control" style="height:80px;resize:none;" placeholder="Nhập ' + col[CTL_DESC] + '" valrule="' + col[CTL_DESC] + ',' + col[VAL_RULE] + '"></textarea>';
				}
				else if (col[CTL_TYPE] == 'cbo') {
					_html += '<select class="form-control" id="cbo' + col[CTL_NAME] + '" sqlid="' + col[SQL_ID] + '" name=cbo"' + col[CTL_TYPE] + col[CTL_NAME] + '" valrule="' + col[CTL_DESC] + ',' + col[VAL_RULE] + '" title=""></select>';
					var cbo = {};
					cbo.name = 'cbo' + col[CTL_NAME];
					cbo.code = col[SQL_ID];
					cboList.push(cbo);
				}
				else if (col[CTL_TYPE] == 'dtp') {
					_html += '<div class="input-icon-right"><input class="form-control " dateformat="' + col[SQL_ID] + '" placeholder="Nhập ' + col[CTL_DESC] + '" id="txt' + col[CTL_NAME] + '" name="txt' + col[CTL_NAME] + '" valrule="' + col[CTL_DESC] + ',' + col[VAL_RULE] + '" title=""><span class="icon -ap icon-calendar22"></span></div>';
					var date = {
						name: col[CTL_NAME],
						format: col[SQL_ID]
					}
					_self.dateList.push(date);
				}
				else if (col[CTL_TYPE] == 'hid') {
					_html += '<input type="hidden" id="txt' + col[CTL_NAME] + '" name="txt' + col[CTL_NAME] + '" >';
				}
				_html += '</div>';
				//_html += '</div>';

			}
			//_html += '</div>';
			_html += '</div>';
		}
		_html += '</form>';
		console.log("div_frm:" + _html);
		$("#" + _self.ctlId).html(_html);
		//load combo

		for (i1 = 0; i1 < cboList.length; i1++) {
			ComboUtil.getComboTag(cboList[i1].name, cboList[i1].code, [], "", {value:'0',text:'Tất cả'}, "sql", '', false);
		}
		//load datetime
		$('input[dateformat]').datepicker({
			defaultDate: new Date(),
			changeYear: true,
			dateFormat: 'dd/mm/yy',
		});


		this.validator = new DataValidator("" + _self.ctlId);//
	}

	this.doAction = function (act, _id) {
		var _self = this;
		var _obj = {};
		if (act == 'd') {
			_obj[_self._keyFld] = _id;
			var sqlJ = _self.buildJson(act, _obj);
			jsonrpc.AjaxJson.ajaxExecuteUpdateJ("d", sqlJ);
			DlgUtil.showMsg("Xóa dữ liệu thành công!");
		}
		else if (act == 'u' || act == 'i') {
			var valid = _self.validator.validateForm();
			//alert('valid='+valid);
			if (valid) {
				_obj[_self._keyFld] = _id;
				FormUtil.setFormToObject(_self._ctlId, '', _obj);
				console.log('_obj=' + JSON.stringify(_obj));
				var sqlJ = _self.buildJson(act, _obj);
				console.log(sqlJ);
				jsonrpc.AjaxJson.ajaxExecuteUpdateJ(act, sqlJ);
				DlgUtil.showMsg("Cập nhật dữ liệu thành công!");
			}
		}
		else {
			console.log('here doAction act=' + act + ' id=' + _id);
			var _obj = {};
			_obj[_self._keyFld] = _id;
			var sqlJ = _self.buildJson("s", _obj);
			console.log('sqlJ=' + JSON.stringify(sqlJ));
			var str = jsonrpc.AjaxJson.ajaxExecuteQueryJ("s", sqlJ);
			console.log('str=' + str);
			var ar = JSON.parse(str);
			console.log('doAction s =' + JSON.stringify(ar[0]));
			if (ar.length > 0) {
				FormUtil.setObjectToForm(_self._ctlId, '', ar[0]);
			}
		}
	}

	this.loadGrid = function () {

		var _self = this;
		var _opt = _self._opts[_self.formCode];

		//console.log('loadGrid dst_code='+dst_code+' _opt._gridId='+_opt._gridId);
		//var sql_par = RSUtil.buildParam("", [_self.formCode]);
		var fltPar = _self.getFilterParam();
		console.log('loadGrid _self.formCode=' + _self.formCode + ' fltPar=' + JSON.stringify(fltPar));
		var _code = _self.formCode;
		var sql_par = [{ "name": "[S]", "type": "[S]", "value": _code }, { "name": "[X]", "type": "[X]", "value": CommonUtil.toHex(JSON.stringify(fltPar)) }];
		//gridData = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._gridSql, sql_par));
		//_self.buildGrid(_opt._gridId, gridData);
		console.log('loadGrid formatter=' + JSON.stringify(_self.formatter));
		var _columns = BTUtil.buildHeader(_opt._grid, { formatter: _self.formatter,event:_self._gridEvent });
		//[{"name":"fld","type":"[S]","value":"123"}]

		BTUtil.loadGrid(_opt._gridId, _columns, _opt._gridSql, sql_par);
		//console.log('loadGrid dst_code='+dst_code+' _columns='+JSON.stringify(_columns));
		//TableUtil.init(_opt._gridId, false, _columns,"ID",_opt._gridSql,sql_par,20);
		//TableUtil.loadGridPage(1);

	}
	buildParamX = function (_par) {
		for (var i1 = 0; i1 < _par.length; i1++) {

		}
		//var _ret=[{"name":"[X]", "value":toHex(_sFilter)}];
	}
}

//------------------------------------------------------------------------------------------------------------------------
/* var insOrUpd = new TableObjMgr();

//act = i,u
var _obj = [];
var sqlJ = insOrUpd.buildJson(act,_tblName,_keyFld,_keyVal,_obj);
var id = jsonrpc.AjaxJson.ajaxExecuteUpdateJ(act, sqlJ); */
TableObjMgr = function () {
	
	//---------------------------------------------------------------------------------------------------------------
	this.buildJson = function (_type,_tblName,_keyFld,_keyVal,_obj) {
		//s={"fld":["FC1","FC2"],"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		//u={"fld":[{"fd":"FC1","tp":"[S]","vl":"1"}],"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		//i={"fld":[{"fd":"FC1","tp":"[S]","vl":"1"}],"tbl":"table",{"key":"id","tp":"[A]"}}
		//d={"tbl":"table","flt":[{"fd":"FC1","tp":"[S]","op":"=","vl":"1"}]}
		var _self = this;
		var rt = {};
		//var _fields = _opt._fields;

		if (_type == 's') {

			var fld = [];
			for (i1 = 0; i1 < _obj.length; i1++) {
				var _cols = _obj[i1];
				fld.push(_cols.fd);
			}
			rt.fld = fld;
		}
		else if (_type == 'd') {
			//rt.flt = FormUtil.copyArray(_opt._filterDefault);
			rt.flt.push({ "fd":_keyFld, "tp": "[I]", "op": "=", "vl": "" + _keyVal });
		}

		if (_type == 'i' || _type == 'u') {
			var _fld = FormUtil.copyArray(_obj);
			
			if (_type == 'u') {
				//rt.flt = FormUtil.copyArray(_opt._filterDefault);
				rt.flt=[];
				rt.flt.push({ "fd":_keyFld, "tp": "[I]", "op": "=", "vl": "" + _keyVal });
			} else {
				
				if(_keyVal){
					
					_fld.push({
						fd: _keyFld,
						tp: "[I]",
						vl: _keyVal
	
					});
				}else{
					_fld.push({
						fd: _keyFld,
						tp: "[A]",
						vl: 0
	
					});
				}
			}
			rt.fld = _fld;
		}
		rt.key=_keyFld;
		rt.tbl =_tblName;
		rt.sqlType = _type;
		return rt;
	}
	
/*
	this.doAction = function (act, _id) {
		var _self = this;
		var _obj = {};
		if (act == 'd') {
			_obj[_self._keyFld] = _id;
			var sqlJ = _self.buildJson(act, _obj);
			jsonrpc.AjaxJson.ajaxExecuteUpdateJ("d", sqlJ);
			DlgUtil.showMsg("Xóa dữ liệu thành công!");
		}
		else if (act == 'u' || act == 'i') {
			var valid = _self.validator.validateForm();
			//alert('valid='+valid);
			if (valid) {
				_obj[_self._keyFld] = _id;
				FormUtil.setFormToObject(_self._ctlId, '', _obj);
				console.log('_obj=' + JSON.stringify(_obj));
				var sqlJ = _self.buildJson(act, _obj);
				console.log(sqlJ);
				jsonrpc.AjaxJson.ajaxExecuteUpdateJ(act, sqlJ);
				DlgUtil.showMsg("Cập nhật dữ liệu thành công!");
			}
		}
		else {
			console.log('here doAction act=' + act + ' id=' + _id);
			var _obj = {};
			_obj[_self._keyFld] = _id;
			var sqlJ = _self.buildJson("s", _obj);
			console.log('sqlJ=' + JSON.stringify(sqlJ));
			var str = jsonrpc.AjaxJson.ajaxExecuteQueryJ("s", sqlJ);
			console.log('str=' + str);
			var ar = JSON.parse(str);
			console.log('doAction s =' + JSON.stringify(ar[0]));
			if (ar.length > 0) {
				FormUtil.setObjectToForm(_self._ctlId, '', ar[0]);
			}
		}
	}

	*/
}
