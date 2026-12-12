function IndTabMgr() {
	var _self=this;
	var config_64 = 0;
	var isUseCompanyField = 0;
	this._formOpt={
		"_keyFld":"IND_ID",
		"_leftId":"divTrrInd",
		"_rightId":"tabInd",
		"_rightTab":"liTabInd",		
		"_treeId": "divTvInd",
		"_treeSql": "FNC011_S25",//"RPTNEW005",
		"treeId": "divTvInd",
		"treeOpt": {
            "parent_icon": "files_folder-14",
            "child_icon": "files_single-content-02",
            "parent": [{ "icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới" }
            ,{ "icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa" }
            ,{ "icon": "li-icon -ap icon-chevron-with-circle-up", "action": "item-up", "title": "Lên" }
            ,{ "icon": "li-icon -ap icon-chevron-with-circle-down", "action": "item-down", "title": "Xuống" }],
            "child": [
                { "icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới" }
                ,{ "icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa" }
                ,{ "icon": "li-icon -ap icon-chevron-with-circle-up", "action": "item-up", "title": "Lên" }
                ,{ "icon": "li-icon -ap icon-chevron-with-circle-down", "action": "item-down", "title": "Xuống" }],
            "fields":{"id":"id","parentid":"parent_id","text":"text"}
			,_type:'tree',
			_selAll:false,
			_maxLevel:0,
			sqlTree:'FNC011_S26',//'FNC011B_005',
        },
        "sqlParentId":"FNC011_S27",//"RPTNEW011",
        "sqlIndType":"FNC011_S28",//"OLARPT001",        
		"sqlTableHeader":"FNC011_S29",//"RPTNEW015",
		"sqlSaveInd":"FNC011_P01",//FNC011_P30
		"sqlDeleteInd":"FNC011_P31",//"RPTNEW021",
		"sqlInsertArrayInd":"FNC011_P32",//"OLARPT016",
		"sqlGetIndDetail":"FNC011_S03",//FNC011_S33
		"sqlSortInd": "FNC011_P34",//"RPTNEW028",
		"sqlGetAllInd": "FNC011_S57",
		"sqlGetTenant": "FNC011_S110",
		"sqlGetConfig": "FNC011_S101",
		"sqlGetFieldCompanyConfig": "FNC011_S103",
	};
		
	this.load=doLoad;
	var _treeMgr = new TreeMgr(_self._formOpt.treeId,_self._formOpt.treeOpt);
	var obj_id; 
	var listOpenedTreeItem=[];
	var importIndMgr;
	var tenant;
	function doLoad() {
		getTenant();
		_initControl();
		_bindEvent();
	}
	function _initControl(){
		var _opt=_self._formOpt;
		obj_id=FormObjData.obj_id;		
		ComboUtil.getComboTag('cboIND_TYPE', _opt.sqlIndType, [], '', '', 'sql', '', false);
		ComboUtil.getComboTag('cboCUMM_IND_TYPE', _opt.sqlIndType, [], '', '', 'sql', '', false);
		var sql_par_config = RSUtil.buildParam("", [tenant_id]);
		var result_config = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetConfig, sql_par_config));

		if (result_config != null && result_config != '') {
			config_64 = result_config[0].CONFIG_64;
		}
		if(config_64 == 1){
			_self.loadTreeInd_V2();
		}else{
			_self.loadTree();
		}
		FormUtil.clearForm(_opt._rightId,"");
		$('#divAllowAddInd2').hide();
		_self.validator = new DataValidator("" + _opt._rightId);

		if(tenant['CONFIG_53'] != 1){
			$('#div_txtORDER_IDX').hide();
		}else{
			$('#div_txtORDER_IDX').show();
			$('#txtORDER_IDX').val(0);
		}
		//getOpenedTreeItem(_opt.treeId);
		let sql_par_get_field_company = RSUtil.buildParam("", [obj_id, tenant_id]);
		let result_field_company = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetFieldCompanyConfig, sql_par_get_field_company));
		if(result_field_company.length > 0){
			isUseCompanyField = result_field_company[0].IS_HAD_COMPANY_FIELD;
		}
	}
	function getOpenedTreeItem(_container) {
        $('#' + _container).children('li').each(function () {
		  if($(this).hasClass('opened'))
		  listOpenedTreeItem.push($(this).children('a').attr('data'));
		});
		
    }
	function _bindEvent() {
		var _opt=_self._formOpt;
		$('#btnAddInd').click(function(){
			// ind_id = -1;
			ind_parent_id = -1;
			FormUtil.clearForm(_opt._rightId,"");
			_self._mode='addnew';
			FormObjData.ind_id=-1;
			FormObjData.ind_parent_id = -1;	
			ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME",ind_parent_id,'');
			$('#divAllowAddInd2').hide();
			$(".do-nicescroll").getNiceScroll().resize();
		});
		$('#aGetInd').click(function(e){
			e.stopImmediatePropagation();
			_self.getInd();
		});
		$('#aGetFieldParent').click(function(e){
			e.stopImmediatePropagation();
			var jsonObj = FormObjData.jsonObj;
			if(jsonObj != null && jsonObj.length > 0 && jsonObj[0].STATUS != CONST.OBJ_STATUS.ACTIVE){
				//chỉ lấy chỉ tiêu cha với đk kiểu chỉ tiêu khác chỉ tiêu nhập liệu
				if($('#cboIND_TYPE').val() != CONST.IND_TYPE.NORMAL){
					EventUtil.setEvent("onGetFieldParent",function(e){			
						DlgUtil.close("dlgGetFieldParent");	
						var field = e.data;
						$('#txtFIELD_PARENT').val(field.FIELD_CODE);
					});
					var myVar={};
					var dlgPopup=DlgUtil.buildPopupUrl('dlgGetFieldParent','dvGetFieldParent','manager.jsp?func=page/olap/FNC024',myVar,'Thông tin danh mục',1200,600);
					$('#dlgGetFieldParentifmView').css('width','1195px').css('height','595px');
					DlgUtil.open("dlgGetFieldParent");
				}
			}
		});
		$('#aGetParentFields').click(function(e){
			e.stopImmediatePropagation();
			var jsonObj = FormObjData.jsonObj;
			if(jsonObj != null && jsonObj.length > 0 && jsonObj[0].STATUS != CONST.OBJ_STATUS.ACTIVE){
				//chỉ lấy chỉ tiêu cha với đk kiểu chỉ tiêu khác chỉ tiêu nhập liệu
				if($('#cboIND_TYPE').val() != CONST.IND_TYPE.NORMAL){
					EventUtil.setEvent("onGetInd",function(e){
						var strIds = '';
						var strCodes = '';
						$.each(e.data.SELARR, function(index, item) {
							strIds += item.FIELD_ID + ',';
							strCodes += item.FIELD_CODE + ',';
						});
						if(strIds !== '') {
							strIds = ',' + strIds;
						}
						if(strCodes !== '') {
							strCodes = strCodes.substring(0, strCodes.lastIndexOf(','));
						}
						$('#tabInd #txtPARENT_FIELD_IDS').val(strIds);
						$('#tabInd #txtPARENT_FIELD_CODES').val(strCodes);
						DlgUtil.close("dlgGetParentFields");
					});
					var myVar={
							obj_id: FormObjData.obj_id,
							cummulative: $('#cboCUMMULATIVE').val(),
							isComField: 1,
							isUseCompanyField:isUseCompanyField
						};
					var dlgPopup=DlgUtil.buildPopupUrl("dlgGetParentFields","dvParentFields","manager.jsp?func=page/olap/FNC017",myVar,'Thông tin danh mục',1200,600);
					$('#dlgGetParentFieldsifmView').css('width','1195px').css('height','595px');
					DlgUtil.open("dlgGetParentFields");
					$(".do-nicescroll").getNiceScroll().resize();

				}
			}
		});
		$('#cboIND_TYPE').change(function(){
			$('#divAllowAddInd2').hide();
			$('#divShowParentFields').hide();
			$('#divShowCumm').hide();
			$('#divShowCummIndTypePri').hide();
			var jsonObj = FormObjData.jsonObj;
			if(jsonObj != null && jsonObj.length > 0){
				if(jsonObj[0].ALLOW_ADD_IND + '' == '1' || jsonObj[0].ALLOW_ADD_IND + '' == '3'){//nếu nhập chỉ tiêu trong danh mục
					if($(this).val()!= CONST.IND_TYPE.NORMAL){
						$('#divAllowAddInd2').show();
						$('#divShowParentFields').show();
						//$('#divShowCumm').show();
						//$('#divShowCummIndTypePri').show();
					} else {
						$('#divAllowAddInd2').show();
						$('#divShowParentFields').show();
						$('#divShowCumm').hide();
						$('#divShowCummIndTypePri').hide();
					}
				} else if(jsonObj[0].ALLOW_ADD_IND + '' == '2'){//nếu nhập chỉ tiêu ngoài danh mục
					$('#divAllowAddInd2').show();
					$('#divShowParentFields').show();
					$('#divShowCumm').hide();
					$('#divShowCummIndTypePri').hide();
				}
			}
		});
		$('#cboCUMMULATIVE').change(function(){
			var val = $(this).val();
			if(val === '0' || val === '1') {
				$('#divShowCummIndType').hide();
				var pfCodes = $('#txtPARENT_FIELD_CODES').val();
				var pfIds = $('#txtPARENT_FIELD_IDS').val();
				if(pfCodes.split(',').length > 1) {
					pfCodes = pfCodes.substring(0, pfCodes.indexOf(','));
					pfIds = pfIds.substring(0, pfIds.indexOf(',', 1) + 1);
					$('#txtPARENT_FIELD_CODES').val(pfCodes);
					$('#txtPARENT_FIELD_IDS').val(pfIds);
				}
			}// else {
			//	$('#divShowCummIndType').show();
			//}
		});
	}
	this.loadTree = function () {
        var _self = this;
        var _opt = _self._formOpt;
        console.log('---------------loadTree obj_id='+obj_id);
        var sql_par=RSUtil.buildParam("",[tenant_id, obj_id]);
        _treeMgr.setOption({par:sql_par});
		_treeMgr.load('',0,0);
        $('#'+_opt._treeId+' a[action=item-select').on('click', function () {
			console.log('_opt._treeId click');
			var _opt=_self._formOpt;
			var _id = $(this).attr('data');
			FormObjData.ind_id = _id;						
			_self.showInfo(_id);
			//viewAttr(attr_id);
        });
        $('#'+_opt._treeId+' a[action=child-add').on('click', function () {
			var _opt=_self._formOpt;
			var _id = $(this).attr('data');
			var sql_par=RSUtil.buildParam("",[tenant_id, obj_id, _id]);
	        var jsonInd = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetIndDetail,sql_par));	  
			
			FormUtil.clearForm(_opt._rightId,"");
			_self._mode='addnew';
			FormObjData.ind_id=-1;
			var ind_parent_id = _id;
			var parent_name=jsonInd[0].IND_NAME;
			ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME",ind_parent_id,parent_name);
			$('#divAllowAddInd2').hide();
			$(".do-nicescroll").getNiceScroll().resize();			
        });                
        $('#'+_opt._treeId+' a[action=item-delete').on('click', function () {
        	var _id = $(this).attr('data');
        	DlgUtil.showConfirm("Bạn có muốn xóa chỉ tiêu?",function(flag) {
				if(flag){
					var _opt=_self._formOpt;					
					//kiểm tra xem có con không		        	
					var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteInd, tenant_id+'$'+obj_id+'$'+_id));
					if(ret > 0){
						alertify.success('Bạn đã xóa chỉ tiêu thành công!');	
						_self.loadTree();
						FormUtil.clearForm(_opt._rightId,"");
					} else {
						switch (ret) {
							case -1:
								alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
								break;
							case -2:
								alertify.error('Bạn không được xóa thuộc tính cha!');
								break;
							case -3:
								alertify.error('Báo cáo chưa được kích hoạt không thể cập nhật!');
								break;
							default:
								alertify.error('Có lỗi xảy ra khi xóa chỉ tiêu!');					
								break;
						}
					}
				}
        	});
        });
        $('#'+_opt._treeId+' a[action=item-up').on('click', function () {
        	var $current = $(this).parent().closest('ul').closest('li');
			var $previous = $current.prev('li');
			var ind_a = $current.find('a').attr('data');
			var ind_b = $previous.find('a').attr('data');
			if(ind_b === undefined){
				ind_b = 0;
			}
			var _opt=_self._formOpt;	
			var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSortInd, tenant_id+'$'+obj_id+'$'+ind_b+'$'+ind_a));
			if(ret > 0){
				alertify.success('Bạn đã sắp xếp chỉ tiêu thành công!');	
				if ($previous.length !== 0) {
					$current.insertBefore($previous);
				}
				return false;
			} else {
				_self.sortAlert(ret, 'up');
			}
			
        });
        
        $('#'+_opt._treeId+' a[action=item-down').on('click', function () {
        	var $current = $(this).parent().closest('ul').closest('li');
			var $next = $current.next('li');
			var ind_a = $current.find('a').attr('data');
			var ind_b = $next.find('a').attr('data');
			if(ind_b === undefined){
				ind_b = 0;
			}
			var _opt=_self._formOpt;	
			var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSortInd, tenant_id+'$'+obj_id+'$'+ind_b+'$'+ind_a));
			if(ret > 0){
				alertify.success('Bạn đã sắp xếp chỉ tiêu thành công!');	
				if ($next.length !== 0) {
					$current.insertAfter($next);
				}
				return false;
			} else {
				_self.sortAlert(ret, 'down');
			}
			
        });	
    }

	this.loadTreeInd_V2 = function () {
		var jsonObj=FormObjData.jsonObj;
		var check = true;
		var dataTree = [];
		let dataSend = {"tenant_id": tenant_id, "obj_id": obj_id};
		$.ajax({
			url: "../BuildTreeInd",
			type: 'POST',
			dataType: 'json',
			contentType: 'application/json; charset=utf-8',
			data: JSON.stringify(dataSend),
			success: function (treeData) {
				console.log(treeData)
				if ($("#divTvInd").data("ui-fancytree")) {
					$("#divTvInd").fancytree("destroy", true);
				}
				$("#divTvInd").fancytree({
					extensions: ["dnd", "filter"],
					source: treeData,
					icon: true,
					init: function(event, data) {
						setTimeout(function() {
							$("#divTvInd .fancytree-container").getNiceScroll().remove();
							$("#divTvInd .fancytree-container").niceScroll({
								cursorcolor: "#ffffff",
								cursorwidth: "0px",
								autohidemode: false
							});
						}, 100);
					},

					activate: function (event, data) {
						let node = data.node;
						var _opt = _self._formOpt;
						var _id = node.key;
						FormObjData.ind_id = _id;
						_self.showInfo(node.key);
					},

					dnd: {
						autoExpandMS: 400,
						preventVoidMoves: true,
						preventRecursiveMoves: true,
						scroll: true, // Bắt buộc để FancyTree tự cuộn
						scrollParent: function(node) {
							return document.getElementById("divTvInd").querySelector(".fancytree-container");
						},

						dragStart: function (node, data) {
							if(jsonObj[0].STATUS == CONST.OBJ_STATUS.ACTIVE){
								alertify.error("Báo cáo đã kích hoạt không thể kéo thả chỉ tiêu!");
								$("#divTvInd").fancytree("destroy", true);
								_self.loadTreeInd_V2();
								return false;
							}
							return true;
						},

						dragEnter: function (targetNode, data) {
							// Nếu khác parent thì không cho
							if (!data.otherNode.parent || !targetNode.parent ||
								data.otherNode.parent.key !== targetNode.parent.key) {
								return false;
							}
							return ["before", "after"];
						},

						dragDrop: function (targetNode, data) {
							// ✅ THỰC HIỆN KÉO THẢ
							window.lastMovedNodeKey2 = data.otherNode.key;
							data.otherNode.moveTo(targetNode, data.hitMode);
							// // ✅ Gửi toàn bộ cấu trúc tree
							let tree = $("#divTvInd").fancytree("getTree");
							let jsonTree = getTreeAsJson(tree.rootNode.children);

							// Gửi JSON toàn bộ tree sau khi kéo
							LoadingUtil.prototype.showLoading(() =>{
								$.ajax({
									url: "../ReIndexInd",
									method: "POST",
									async: false,
									contentType: "application/json",
									data: JSON.stringify(jsonTree),
									success: function () {
										// alertify.success("Kéo thả chỉ tiêu thành công!");
										_self.loadTreeInd_V2();
										LoadingUtil.prototype.showLoading(function () {
											setTimeout(function (){
												 const treeTmp = $("#divTvInd").fancytree("getTree");
												 // ✅ Nếu có node được lưu từ trước thì expand node cha nó (hoặc bản thân nó)
												 if (window.lastMovedNodeKey2) {
													 let node = treeTmp.getNodeByKey(window.lastMovedNodeKey2);
													 if (node) {
														 node.makeVisible(); // Scroll tới nếu bị khuất
														 node.setActive(true); // Active node đó
														 node.scrollIntoView({ align: "center" });
														 // node.setExpanded(true); // Expand nếu có con
													 }
													 // ✅ Clear sau khi sử dụng
													 window.lastMovedNodeKey2 = null;
												 }
											 }, 300);
										});
										alertify.success("Kéo thả chỉ tiêu thành công!");
									},
									error: function () {
										alertify.error("Lỗi kéo thả chỉ tiêu!");
										_self.loadTreeInd_V2();
									}
								});
							});
						}
					},

					renderNode: function (event, data) {
						let node = data.node;
						let $span = $(node.span);

						$span.find("img").remove();
						$span.find(".custom-icon").remove();
						$span.find('.node-actions').remove();

						if (node.data.icon) {
							let $icon = $("<span>")
								.addClass("custom-icon " + node.data.icon)
								.css({
									marginRight: "6px",
									display: "inline-block",
									fontSize: "20px",
									color: "#CE7A58"
								});
							$span.find(".fancytree-title").prepend($icon);
						}

						// Menu ⋮
						const $actions = $(`
                            <span class="node-actions" ">
                            <span class="icon -ap icon-dots-three-vertical"></span>
                            <div class="action-menu">
                                <div class="action-add" style="padding: 5px 10px; cursor: pointer;"><span style="display: inline; color: #CE7A58" class="-ap li-icon icon-plus"></span> Thêm mới</div>
                                <div class="action-delete" style="padding: 5px 10px; cursor: pointer;"><span style="display: inline; color: #CE7A58" class="-ap li-icon icon-trash"></span> Xóa</div>
                            </div>
                            </span>
                        `).appendTo($span);


						$actions.off('click').on('click', function (e) {
							e.stopPropagation();
							$('.action-menu').not($(this).find('.action-menu')).hide();
							$(this).find('.action-menu').toggle();
						});

						$actions.find('.action-add').on('click', function (e) {
							e.stopPropagation();
							$(".action-menu").hide();
							var _opt=_self._formOpt;
							var _id =  node.key;
							var sql_par=RSUtil.buildParam("",[tenant_id, obj_id, _id]);
							var jsonInd = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetIndDetail,sql_par));

							FormUtil.clearForm(_opt._rightId,"");
							_self._mode='addnew';
							FormObjData.ind_id=-1;
							var ind_parent_id = _id;
							var parent_name=jsonInd[0].IND_NAME;
							ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME",ind_parent_id,parent_name);
							$('#divAllowAddInd2').hide();
							$(".do-nicescroll").getNiceScroll().resize();
						});

						$actions.find('.action-delete').on('click', function (e) {
							e.stopPropagation();
							$(".action-menu").hide();
							var _id = node.key;
							DlgUtil.showConfirm("Bạn có muốn xóa chỉ tiêu?",function(flag) {
								if(flag){
									var _opt=_self._formOpt;
									//kiểm tra xem có con không
									var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteInd, tenant_id+'$'+obj_id+'$'+_id));
									if(ret > 0){
										alertify.success('Bạn đã xóa chỉ tiêu thành công!');
										_self.loadTreeInd_V2();
										FormUtil.clearForm(_opt._rightId,"");
									} else {
										switch (ret) {
											case -1:
												alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
												break;
											case -2:
												alertify.error('Bạn không được xóa thuộc tính cha!');
												break;
											case -3:
												alertify.error('Báo cáo chưa được kích hoạt không thể cập nhật!');
												break;
											default:
												alertify.error('Có lỗi xảy ra khi xóa chỉ tiêu!');
												break;
										}
									}
								}
							});
						});
						$(document).off('click.hideActionMenu').on('click.hideActionMenu', function () {
							$(".action-menu").hide();
						});
					}
				});
			},
			error: function () {
				console.log("Lỗi lấy dữ liệu cây");
			}
		});
	};

	function getTreeAsJson(nodes) {
		return nodes.map(node => {
			return {
				id: node.key,
				title: node.title,
				locked: node.data.locked || false,
				children: node.children ? getTreeAsJson(node.children) : []
			};
		});
	}
	
	this.sortAlert = function(ret, type){
		switch (ret) {
		case -1:
			alertify.error('Báo cáo đã được kích hoạt không thể sắp xếp!');
			break;
		case -2:
			if(type === 'down'){
				alertify.error('Chỉ tiêu này đã là chỉ tiêu cuối cùng!');
			}else if(type === 'up'){
				alertify.error('Chỉ tiêu này đã là chỉ tiêu đầu tiên!');
			}else{
				alertify.error('Có lỗi xảy ra khi sắp xếp chỉ tiêu!');
			}
			break;
		default:
			alertify.error('Có lỗi xảy ra khi sắp xếp chỉ tiêu!');					
			break;
		}	
	}
	
	this.showInfo=function(_id) {
		var _opt=_self._formOpt;
		var sql_par=RSUtil.buildParam("",[tenant_id, obj_id, _id]);
		var oneObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetIndDetail,sql_par));	  	
		console.log('showInfo_oneObj: ' + JSON.stringify(oneObj));
		
		if(oneObj != null && oneObj.length > 0){	
			var _rec=oneObj[0];			
			console.log('_rec_before: ' + JSON.stringify(_rec));
			if(_rec.CUMM_IND_TYPE === undefined || _rec.CUMM_IND_TYPE === null || _rec.CUMM_IND_TYPE === 0) {
				_rec.CUMM_IND_TYPE = 1;
			}
			// console.log('_rec_after: ' + JSON.stringify(_rec));
			FormUtil.setObjectToForm(_opt._rightId,"",_rec);
			if(!_rec.ORDER_IDX){
				$('#txtORDER_IDX').val("");
			}
			if(_rec.ALLOW_ADD_IND == 1 || _rec.ALLOW_ADD_IND == 3){//nếu nhập chỉ tiêu trong danh mục
				if(_rec.IND_TYPE != CONST.IND_TYPE.NORMAL){
					$('#divAllowAddInd2').show();
				}
			}
			if(_rec.CUMMULATIVE === 0) {
				$('#divShowCummIndType').hide();
			} else {
				$('#divShowCummIndType').show();
			}
		}
	}
	
	this.doSave = function () {
		console.log('Ind doSave');
		var _self = this;
		var _opt=_self._formOpt;
		var objSave = {};
		var obj_id=FormObjData.obj_id;
		var _id=FormObjData.ind_id;
		var valid = _self.validator.validateForm();
		//alert('valid='+valid);
		if (valid) {
			objSave[_opt._keyFld] = _id.toString();
			FormUtil.setFormToObject(_opt._rightId, '', objSave);
			if(objSave.CUMMULATIVE === '0') {
				objSave.FIELD_PARENT = objSave.PARENT_FIELD_CODES;
			}
			console.log('objSave: ' + JSON.stringify(objSave));
			//thực hiện validate công thức trước khi thêm mới
			//LẤY DANH SÁCH THUÔC TÍNH CỦA BÁO CÁO			
			var sql_par = RSUtil.buildParam("",[tenant_id, obj_id]);
			var jsonListInd = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAllInd, sql_par));
			if(_id == -1 ){
				jsonListInd.push({IND_CODE: objSave.IND_CODE});
			}
			//nếu là thêm mới thì add thêm 
			var checkFormula = validateFormula(objSave.FORMULA, jsonListInd, objSave.IND_CODE);
			if(objSave.ORDER_IDX.length > 10){
				DlgUtil.showMsg("Thứ tự hiển thị tối đa 10 ký tự!");
				return;
			}
			objSave["IS_HAD_COMPANY_FIELD"] = isUseCompanyField+"";
			if(checkFormula.err > 0){
				var ret = jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveInd, tenant_id+'$'+obj_id+'$'+JSON.stringify(objSave));
				ret=parseInt(ret);
				if(ret > 0){					
					if(_id > 0){
						alertify.success('Bạn đã cập nhật chỉ tiêu thành công!');
					} else {
						alertify.success('Bạn đã thêm mới chỉ tiêu thành công!');
					}
					if(config_64){
						_self.loadTreeInd_V2()
					}else{
						_self.loadTree();
					}
					_id=ret;
					FormObjData.ind_id=_id;
					_self.showInfo(_id);
				} else {
					switch (ret) {
						case -1:
							alertify.error('Mã chỉ tiêu đã tồn tại!');
							break;
						case -2:
							alertify.error('Mã lĩnh vực không tồn tại!');
							break;	
						case -3:
							alertify.error('Báo cáo chưa được kích hoạt không thể cập nhật!!');
							break;	
						case -4:
							alertify.error('Bạn hãy nhập lĩnh vực!');
							break;	
						case -5:
							alertify.error('Mã chỉ tiêu cha không tồn tại!');
							break;	
						case -6:
							alertify.error('Mã chỉ tiêu đã tồn tại trong báo cáo!');
							break;
						case -7:
							alertify.error('Mã lĩnh vực chưa tồn tại hoặc chưa phân quyền!');
							break;
						default:
							if(FormObjData.ind_id > 0){
								alertify.error('Có lỗi xảy ra khi cập nhật chỉ tiêu!');
							} else {
								alertify.error('Có lỗi xảy ra khi thêm mới chỉ tiêu!');
							}
							break;
					}
				}
			} else {
				alertify.error(checkFormula.msg);
			}
		}
	}
	function validateFormula(_formula, jsonInd, currentIndCode){		
		try {
			if(FormUtil.isEmpty(_formula)) return {err:1, msg: ''};
			var _formulaTmp = FormUtil.unescape(_formula);
			if(jsonInd!= null && jsonInd.length > 0){
				var _fd = _formula.match(/\{(.*?)\}/ig);
				//kiểm tra xem các thành phần có đúng mã thuộc tính không
				for(var i = 0; i< _fd.length; i++) {
					var item = _fd[i].replace('{', '').replace('}','');	
					var ind_code = '';
					
					ind_code = item;					
					var jsonIndTmp =  jQuery.grep(jsonInd, function (n, i) {
			            return (n.IND_CODE == ind_code);
			        });	
					if(jsonIndTmp.length == 0) {
						return {err:-2, msg: 'Chỉ tiêu ' + ind_code + ' chưa được khai báo'};
					}		
					
					//kiểm tra công thức có chứa mã chỉ tiêu của chính nó không
					if(ind_code == currentIndCode) {
						return {err:-3, msg: 'Công thức không được chứa chính chỉ tiêu đang khai báo'};
					}
				}
				//kiểm tra công thức
				for(var i = 0; i< _fd.length; i++) {
					_formulaTmp = _formulaTmp.replace(_fd[i], '1');				
				}
				try{
					var checkRule = Number.isFinite(eval(_formulaTmp));		//nếu công thực thực thị là chia cho 0 thì vẫn cho phép		
					return {err:1, msg: ''};
				}catch(ex){
					return {err:-99, msg: 'Không xác định được công thức'};
				}
				
			} else {
				return {err:-1, msg: 'Chỉ tiêu chưa được khai báo'};
			}
		} catch(e){
			return {err:-99, msg: 'Không xác định được công thức'};
		}		
	}
	this.getInd = function(){	
		var _opt = _self._formOpt;
		//chỉ lấy danh mục khi trang thái báo cáo là chưa kích hoạt
		var jsonObj=FormObjData.jsonObj;
		if(jsonObj != null && jsonObj.length > 0){			
			if(jsonObj[0].STATUS == CONST.OBJ_STATUS.INACTIVE){		
				EventUtil.setEvent("onGetInd",function(e){	
					var selArr=[];
					var parent_id = $('#tabInd #txtPARENT_NAME').attr('val');
					for(var i=0; i< e.data.SELARR.length; i++){
						var item = e.data.SELARR[i];
						item.PARENT_ID = parent_id == '-1' ? '' : parent_id;
						selArr.push(item);
					}
					var objSave = new Object();
					objSave.OBJ_ID = e.data.OBJ_ID;
					console.log('XXXXXXXXXXXXXXXXXXXX:output='+objSave.OBJ_ID);
					objSave.SELARR = selArr;
					var rt = JSON.parse(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlInsertArrayInd, JSON.stringify(objSave)));
					if(config_64 == 1){
						_self.loadTreeInd_V2();
					}else{
						_self.loadTree();
					}
					FormUtil.clearForm(_opt._rightId,"");
					$('#tabInd #txtPARENT_NAME').attr('val', '');
					DlgUtil.close("dlgGetInd");
				});
				var myVar={
						obj_id: FormObjData.obj_id,
						isUseCompanyField:isUseCompanyField
					};
				console.log('XXXXXXXXXXXXXXXXXXXX:input='+FormObjData.obj_id);
				var dlgPopup=DlgUtil.buildPopupUrl("dlgGetInd","dvGetInd","manager.jsp?func=page/olap/FNC017",myVar,'Thông tin danh mục',1200,600);
				$('#dlgGetIndifmView').css('width','1195px').css('height','595px');
				DlgUtil.open("dlgGetInd");
				$(".do-nicescroll").getNiceScroll().resize();
			}
		}
	}

	function getTenant(){
		var _opt=_self._formOpt;
		var sql_par=RSUtil.buildParam("",[tenant_id]);
		tenant = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetTenant,sql_par))[0];
	}
}
