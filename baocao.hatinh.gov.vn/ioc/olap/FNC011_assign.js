function PopupOrgMgr(_parent) {
	var _self=this;
	this._formOpt={
		"_gridId":"gridOrg",
        "_gridSql":"FNC011_S01",//"FNC011_002",
        "sqlOrgType":"FNC011_S02",//"FNC011_001",
        "sqlSaveOrg":"FNC011_P03",//"FNC011_003",
        "sqlDelOrg":"FNC011_P04",//"FNC011_005"        
	};
	this._parent=_parent;
	this.load=doLoad;
	var obj_id; 
	var checkedRowOrg = [];
	function doLoad(strOrgType) {
		var _opt=_self._formOpt;
		checkedRowOrg = [];
		obj_id=FormObjData.obj_id;
		var sql_par=RSUtil.buildParam("",[strOrgType, strOrgType]);
		ComboUtil.getComboTag('slOrgType', _opt.sqlOrgType, sql_par, "",  {value:'-1',text:'--Chọn loại Đơn vị--'}, "sql", '', false);
		_loadGridOrg();		
		_bindEvent();
	}
	
	function _bindEvent() {
		var _opt=_self._formOpt;
		$('#slOrgType').change(function(e){
			_loadGridOrg();
		});
		$('#btnClosePopupOrg').click(function(e){	
			e.stopImmediatePropagation();
			$('#addObjectOrg').modal('toggle');
		});		
		$('#ipOrgName').keypress(function(e){
			var keycode = (e.keyCode ? e.keyCode : e.which);
			if(keycode == '13') {
				_loadGridOrg();
			}
		})
		$('#btnGetOrg').click(function(e){
			e.stopImmediatePropagation();
			var arrayOrg = [];
			$.each(checkedRowOrg, function(index, value) {
			    //lấy ds combo event type theo value.org_id
				$('select[name="slEventType"][org_id="'+ value.ORG_ID +'"]').each(function(){
					arrayOrg.push({ORG_ID: value.ORG_ID.toString(), EVENT_TYPE: $(this).val()})
				})
			});
			if(arrayOrg.length == 0){
				alertify.error('Bạn hãy chọn đơn vị!');
			} else {
				var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveOrg, tenant_id+'$'+obj_id+'$'+JSON.stringify(arrayOrg)));
				if(ret > 0){
					_self._parent.showInfo();
					alertify.success('Bạn đã cập nhật thành công!');
				} else {
					alertify.error('Bạn cập nhật không thành công!');
				}
				//thực hiện insert dl vào db và close model
				$('#addObjectOrg').modal('toggle');
			}
		});	
		
	}
	function _loadGridOrg(){		
		var _opt=_self._formOpt;
		//chỉ lấy các đơn vị mà loại đơn vị khác với loại đơn vị đã lựa chọn bên tay trái
		//lấy tất cả các org_type trên select org_type
		var options = $('#slOrgType option');
		var values = $.map(options ,function(option) {
			if(option.value != '-1'){
				return option.value;
			}
		});
		var strOrgType = ',' + values.join(',') + ',';
		var _searchInfo=$('#ipOrgName').val().toUpperCase();
		var _orgType=$('#slOrgType').val();
		var sqlParam=[{"name":"[0]","value": tenant_id}, {"name":"[1]","value": _orgType}, {"name":"[2]","value": _orgType}, {"name":"[3]","value": strOrgType}, {"name":"[4]","value": _searchInfo}];
		var postdata= {
			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
			 	"fcode":jsonrpc.AjaxJson.fcode,
			 	"uuid":jsonrpc.AjaxJson.uuid,
			 	"params":[RSUtil.encode(_opt._gridSql)],
			 	"options":sqlParam
			 };
		var querydata=JSON.stringify(postdata);
		console.log('querydata='+querydata);
		querydata=CommonUtil.toHex(querydata);
		var _eventTypeFormatter=function (value, row, index) {
		    return [
		      '<select name="slEventType" rIdx="'+ index +'" org_id="'+ row.ORG_ID +'" class="form-control">'
		      ,'<option value="1">Nhập liệu</option>'
		      //,'<option value="4">Nhập liệu/ Tổng hợp cha con</option>'
		      ,'<option value="2">Tổng hợp liên kết</option>'
		      ,'<option value="3">Tổng hợp cha con</option>'
		      ,'</select>'
		    ].join('');
		};
		$('#'+_opt._gridId).bootstrapTable('destroy').bootstrapTable({
			escape:true,
			columns : [
				{field : '',title : '',sortable : false,align : 'center',checkbox : true},
				{field : 'ROW_N',title : 'STT',sortable : false,align : 'center'},
				{field : 'ORG_CODE',title : 'Mã đơn vị',sortable : false,align : 'left', width: '150'},
				{field : 'ORG_NAME',title : 'Tên đơn vị',sortable : false,align : 'left'},
				{field : 'FULL_NAME',title :  tenant_id == 138 ? 'Đơn vị cấp trên' : 'Đơn vị cha',sortable : false,align : 'left'},
				{field : 'ORG_TYPE',title : 'Cấp đơn vị',sortable : false,align : 'left',width: '150',},
				{field : '',title : 'Kiểu báo cáo',sortable : false,align : 'left',width: '150',formatter: _eventTypeFormatter}
			],
			url: ctx+'/RestService',
            pageSize: 10,
            pageList: [10, 50, 100],
            queryParams: function(p) {
        		var rt={
        				postData:querydata, type: "json", searchTerm: p.search, sidx: p.sort,
        	            sord: p.order, rows: p.limit, page: (p.offset / p.limit)+1
        	        };
        		return rt;
            },
            pagination: true,
            sidePagination: 'server',
            clickToSelect: false,
            stickyHeader: true,
            fixedColumns: true,
      		fixedNumber: 1,
            stickyHeaderOffsetLeft: '3em',
            stickyHeaderOffsetRight: '3em',            
            singleSelect: false
		}).on('check.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowOrg.push({ORG_ID: row.ORG_ID});
		}).on('uncheck.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			$.each(checkedRowOrg, function(index, value) {
			    if (value.ORG_ID === row.ORG_ID) {
			    	checkedRowOrg.splice(index,1);
			    }
			});
		}).on('check-all.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowOrg = [];
			$.each(row, function(index, value) {
				checkedRowOrg.push({ORG_ID: value.ORG_ID});
			});
		}).on('uncheck-all.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowOrg = [];
		});
	}
}

function AssignTabMgr() {
	var _self=this;
	this._formOpt={
		"_keyFld":"IND_ID",
		"_leftId":"divObjOrgInput",
		"_rightId":"tabObjOrgInput",
		"_rightTab":"liTabObjOrgInput",
		
		"_treeId": "divTvOrgTypeInput",
		"_treeSql": "FNC011_S49",//"RPTNEW012",
        "_treeOpt": {
            "parent_icon": "shopping_credit-card",
            "child_icon": "shopping_credit-card",
            "parent": [{ "icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa" }],
            "child": [{ "icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới" }
                , { "icon": "fa li-icon fa-eye", "action": "child-view", "title": "Xem" }]
        },
        "_gridId":"gridObjectOrg",
        "_gridSql":"FNC011_S05",
        "sqlGrantedOrg":"FNC011_S05",
        "sqlOrgType":"FNC011_S02",
        "sqlSearchOrg":"FNC011_S01",
        "sqlDelOrg":"FNC011_P04",		
		"sqlSaveOrgType":"FNC011_P06",//"RPTNEW024",
		"sqlGetObj":"FNC011_S07",//"RPTNEW001",
		"eventInput":"1",
		"eventSumByLink":"2",
		"eventAutoSum":"3",
		"eventInputAndSum":"4",
	};
	this.saveOrg=function(par){
		var arrayOrg = [];
		$.each(checkedRowOrg, function(index, value) {
		    //lấy ds combo event type theo value.org_id
			$('select[name="slEventType"][org_id="'+ value.ORG_ID +'"]').each(function(){
				arrayOrg.push({ORG_ID: value.ORG_ID.toString(), EVENT_TYPE: $(this).val()})
			})
		});
		var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveOrg, tenant_id+'$'+obj_id+'$'+JSON.stringify(arrayOrg)));
		if(ret > 0){
			_self._parent.showInfo();
			alertify.success('Bạn đã cập nhật thành công!');
		} else {
			alertify.error('Bạn cập nhật không thành công!');
		}
		//thực hiện insert dl vào db và close model
		$('#addObjectOrg').modal('toggle');
	}
	
	//if(__opt) this._formOpt=__opt;
	//this._container=_container;
	this.load=doLoad;
	var _treeMgr = new TreeMgr();
	var _popMgr=new PopupOrgMgr(this);
	//var obj_id; 
	var checkedRowObjectOrg=[];
	function doLoad() {
		_initControl();
		_bindEvent();
	}
	function _initControl(){
		var _opt=_self._formOpt;
		obj_id=FormObjData.obj_id;
		//console.log('InfoTabMgr FormObjData.jsonObj='+JSON.stringify(FormObjData.jsonObj));
		_self.loadTree();
		_self.showInfo();
		_self.validator = new DataValidator("" + _opt._rightId);
	}
	function _bindEvent() {
		var _opt=_self._formOpt;
		$('#btnAddObjectOrg').click(function(){	
			$('#ipOrgName').val('');
			var strOrgType = '';
			$('#'+_opt._treeId+' input[type="checkbox"][ctltype="listitem"]').each(function(){
				if($(this).prop('checked') == true){
					strOrgType += ',' + $(this).attr('itemid');
				}
			});	
			$('#'+_opt._treeId+' input[type="checkbox"][ctltype="event"]').each(function(){
				if($(this).prop('checked') == true){
					strOrgType += ',' + $(this).attr('itemid');
				}
			});	
			if(strOrgType != ''){
				strOrgType += strOrgType + ',';
			} else {
				strOrgType = ',-1,';
			}
			_popMgr.load(strOrgType);
		});	
		$('#btnDeleteObjectOrg').click(function(e){
			e.stopImmediatePropagation();				
				var arrayOrg =[];
				$.each(checkedRowObjectOrg, function(index, value) {
					arrayOrg.push({ORG_ID: value.ORG_ID.toString()});
				});
				if(arrayOrg.length == 0){
					alertify.error('Bạn hãy chọn đơn vị cần xóa!');
				} else {
					DlgUtil.showConfirm("Bạn có muốn xóa phân quyền?",function(flag) {
						if(flag){
							var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDelOrg, tenant_id+'$'+obj_id+'$'+JSON.stringify(arrayOrg)));
							if(ret > 0){
								alertify.success('Bạn đã cập nhật thành công!');
								_self.showInfo();
							} else {
								alertify.error('Bạn cập nhật không thành công!');
							}
						}
					});
				}				
		});
	}
	
	function _selectList(_container,lstSel,ctlval){
		if(lstSel != ''){
			var sel_ar = lstSel.split(',');	
			for(var i=0; i< sel_ar.length; i++){
				var selId = sel_ar[i];
				$('#'+_container+' input[type="checkbox"][ctltype="listitem"][itemid="'+ selId +'"]').each(function(){
					$(this).prop('checked', true);
				});
				$('#'+_container+' input[type="checkbox"][ctltype="event"][itemid="'+ selId +'"][value="'+ctlval+'"]').each(function(){
					$(this).prop('checked', true);
				});
			}
		}	
	}
	function _buildList(_container,data_ar) {
		var _html='';
		_html += '<ul class="list-tree-check">';
		for(var i1=0;i1<data_ar.length;i1++) {
			var itm=data_ar[i1];
			_html += '<div class="item">';
			_html += '<div class="check-action">';
			_html += '<input type="checkbox" class="check" ctltype="listitem" itemid="'+ itm.ID +'" readonly="readonly" disabled="disabled">';
			_html += '<span class="name">'+ itm.TEXT +'</span>';
			_html += '</div>';
			_html += _buildDropDown(itm.ID);
			_html += '</div>';				
		}
		_html += '</ul>';
		$('#'+_container).html(_html);
	}
	function _buildDropDown(id){
		var _data=[{"name":"Nhập liệu","ctltype":"event","value":"1"}
		//,{"name":"Nhập liệu/ Tổng hợp cha con","ctltype":"event","value":"4"}
		,{"name":"Tổng hợp liên kết","ctltype":"event","value":"2"}
		,{"name":"Tổng hợp cha con","ctltype":"event","value":"3"}
		];
		var _html = '<div class="dropdown open">';
		_html += '<a href="#" data-toggle="dropdown" class="main tright block" aria-expanded="true">Kiểu báo cáo</a>';
		_html += '<ul class="dropdown-menu dropdown-menu-right">';
		for(var i1=0;i1<_data.length;i1++) {
			var itm=_data[i1];
			_html += '<li class="pad5">';
			_html += '<div class="check-action">';
			_html += '<input type="checkbox" class="check" ctltype="'+itm.ctltype+'" value="'+itm.value+'" itemid="'+ id +'">';
			_html += '<span class="name">'+itm.name+'</span>';
			_html += '</div>';
			_html += '</li>';
		}
		_html += '</ul>';
		_html += '</div>';
		return _html;
	}
	function _loadList(_ctlId,_listData,_jsonObj){
		var _opt=_self._formOpt;
		if(_jsonObj != null && _jsonObj.length > 0){
			var _itm=_jsonObj[0];
			//hiển thị loại đơn vị
			//var newData = TreeUtil._makeTree({id:"id",parentid:"parent_id"},jsonOrgType);
			//Tree.init("divTvOrgTypeInput", newData, 2, "rpt.treeOrgTypeInput_click","files_folder-14","files_single-content-02", [], []);
			_buildList(_ctlId,_listData);
			_selectList(_ctlId,_itm.ORG_TYPE,_opt.eventInput);
			_selectList(_ctlId,_itm.SUM_ORG_TYPE,_opt.eventSumByLink);
			_selectList(_ctlId,_itm.AUTOSUM_ORG_TYPE,_opt.eventAutoSum);
			_selectList(_ctlId,_itm.INPUT_AND_SUM_ORG_TYPE,_opt.eventInputAndSum);

			$('input[type="checkbox"][ctltype="event"]').on('change', function() {
				var _id= $(this).attr('itemid');
				$('input[type="checkbox"][ctltype="event"][itemid="'+ _id +'"]').not(this).prop('checked', false);
				$('input[type="checkbox"][ctltype="listitem"][itemid="'+ _id +'"]').prop('checked', $(this).prop('checked'));
			});
		}
	}
	
	this.loadTree = function () {
        var _self = this;
        var _opt = _self._formOpt;
        console.log('---------------loadTree obj_id='+obj_id);
        var sql_par=RSUtil.buildParam("",[tenant_id, ','+tenant_id+',']);
        var dataTree = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._treeSql, sql_par));
        FormObjData.assignData=FormUtil.copyArray(dataTree);
        console.log('loadTree dataTree='+JSON.stringify(dataTree));
        _loadList(_opt._treeId,dataTree,FormObjData.jsonObj);
    }
	this.showInfo=function() {
		var _opt=_self._formOpt;
		var sqlParam=[{"name":"[0]","value": tenant_id}, {"name":"[1]", "value": obj_id}];
		var postdata= {
			 	"func":"ajaxExecuteQueryPaging","fcode":jsonrpc.AjaxJson.fcode,
			 	"fcode":jsonrpc.AjaxJson.fcode,
			 	"uuid":jsonrpc.AjaxJson.uuid,
			 	"params":[RSUtil.encode(_opt.sqlGrantedOrg)],
			 	"options":sqlParam
			 };	
		var querydata=JSON.stringify(postdata);
		querydata=CommonUtil.toHex(querydata);
		var _operateEvents = {
				'click .remove': function (e, value, row, index) {
					DlgUtil.showConfirm("Bạn có muốn xóa phân quyền?",function(flag) {
						if(flag){
							var arrayOrg =[];
							arrayOrg.push({ORG_ID: value.toString()})
							var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDelOrg, tenant_id+'$'+obj_id+'$'+JSON.stringify(arrayOrg)));
							if(ret > 0){
								//loadGridObjectOrg();
								alertify.success('Bạn đã cập nhật thành công!');
								_self.showInfo();
							} else {
								alertify.error('Bạn cập nhật không thành công!');
							}

						}
					})
				}
			};
		var _deleteObjectOrgFormatter=function (value, row, index) {			
		    return [
		      '<a class="remove" href="#" title="Xóa" name="deleteObjectOrg" org_id="'+ row.ORG_ID +'">',
		      '<i class="fa fa-trash"></i>',
		      '</a>'
		    ].join('');		
		};
		checkedRowObjectOrg = [];
		var columns = [
			{field : '',title : '',sortable : false,align : 'center',checkbox : true},
			{field : 'ROW_N',title : 'STT',sortable : false,align : 'center'},
			{field : 'ORG_CODE',title : 'Mã đơn vị',sortable : false,align : 'left', width: '150'},
			{field : 'ORG_NAME',title : 'Tên đơn vị',sortable : false,align : 'left'},
			{field : 'FULL_NAME',title :  tenant_id == 138 ? 'Đơn vị cấp trên' : 'Đơn vị cha',sortable : false,align : 'left'},
			{field : 'ORG_TYPE',title : 'Cấp đơn vị',sortable : false,align : 'left',width: '150',},
			{field : 'TYPE',title : 'Kiểu báo cáo',sortable : false,align : 'left',width: '150'}			
			];
		//kiếm tra xem báo cáo đã được kích hoạt chưa
		var jsonObj = FormObjData.jsonObj;
		if(jsonObj != null && jsonObj.length > 0){
			if(jsonObj[0].STATUS ==CONST.OBJ_STATUS.INACTIVE){
				columns.push({field : 'ORG_ID',title : 'Thao tác',sortable : false,align : 'center',width: '100',events: _operateEvents,formatter: _deleteObjectOrgFormatter});
			}
		}
		$('#'+_opt._gridId).bootstrapTable('destroy').bootstrapTable({
			escape:true,
			columns : columns,
			url: ctx+'/RestService',
            pageSize: 10,
            pageList: [10, 50, 100],
            queryParams: function(p) {
        		var rt={ postData:querydata, type: "json", searchTerm: p.search, sidx: p.sort,
        	            sord: p.order, rows: p.limit, page: (p.offset / p.limit)+1 };
        		return rt;
            },
            pagination: true,
            sidePagination: 'server',
            clickToSelect: false,          
            singleSelect: false
		}).on('check.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowObjectOrg.push({ORG_ID: row.ORG_ID});
		}).on('uncheck.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			$.each(checkedRowObjectOrg, function(index, value) {
			    if (value.ORG_ID === row.ORG_ID) {
			    	checkedRowObjectOrg.splice(index,1);
			    }
			});
		}).on('check-all.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowObjectOrg = [];
			$.each(row, function(index, value) {
				checkedRowObjectOrg.push({ORG_ID: value.ORG_ID});
			});
		}).on('uncheck-all.bs.table', function (e, row) {
			e.stopImmediatePropagation();
			checkedRowObjectOrg = [];
		});
		$(".do-nicescroll").getNiceScroll().resize()
	}
	
	this.doSave = function (_id) {
		var _opt=_self._formOpt;
		var arrayOrgType = [];
		$('#divTvOrgTypeInput input[type="checkbox"][ctltype="event"][value="'+ _opt.eventInput +'"]').each(function(){
			if($(this).prop('checked') ==true){
				arrayOrgType.push($(this).attr('itemid'));
			}
		});
		var strOrgType = '';
		if(arrayOrgType.length > 0){
			strOrgType = ',' + arrayOrgType.join(',') + ',';
		}	
		var arraySumOrgType = [];
		$('#divTvOrgTypeInput input[type="checkbox"][ctltype="event"][value="'+ _opt.eventSumByLink +'"]').each(function(){
			if($(this).prop('checked') ==true){
				arraySumOrgType.push($(this).attr('itemid'));
			}
		});
		var strSumOrgType = '';
		if(arraySumOrgType.length > 0){
			strSumOrgType = ',' + arraySumOrgType.join(',') + ',';
		}
		var arrayAutoSumOrgType = [];
		$('#divTvOrgTypeInput input[type="checkbox"][ctltype="event"][value="'+ _opt.eventAutoSum +'"]').each(function(){
			if($(this).prop('checked') ==true){
				arrayAutoSumOrgType.push($(this).attr('itemid'));
			}
		});
		var strAutoSumOrgType = '';
		if(arrayAutoSumOrgType.length > 0){
			strAutoSumOrgType = ',' + arrayAutoSumOrgType.join(',') + ',';
		}

		var arrayInputAndSumOrgType = [];
		$('#divTvOrgTypeInput input[type="checkbox"][ctltype="event"][value="'+ _opt.eventInputAndSum +'"]').each(function(){
			if($(this).prop('checked') ==true){
				arrayInputAndSumOrgType.push($(this).attr('itemid'));
			}
		});
		var strInputAndSum = '';
		if(arrayInputAndSumOrgType.length > 0){
			strInputAndSum = ',' + arrayInputAndSumOrgType.join(',') + ',';
		}
		var ret = Number(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveOrgType, tenant_id+'$'+obj_id+'$'+strOrgType+'$'+strSumOrgType+'$'+strAutoSumOrgType+'$'+strInputAndSum));
		if(ret > 0){
			var sql_par=RSUtil.buildParam("",[tenant_id, obj_id]);
			var _opt=_self._formOpt;
			var sql_par=RSUtil.buildParam("",[tenant_id, obj_id]);
	        var jsonObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetObj, sql_par));	        
			FormObjData.jsonObj = jsonObj;			
			_self.loadTree();
			alertify.success('Bạn đã cập nhật đơn vị thực hiện thành công!');						
		} else {
			switch (ret) {
				case -1:
					alertify.error('Báo cáo đã được kích hoạt không thể cập nhật!');
					break;								
				default:
					alertify.error('Có lỗi xảy ra khi cập nhật đơn vị thực hiện!');					
					break;
			}
		}
	}
}

