/*
 * Chức năng: THIẾT KẾ BÁO CÁO DỮ LIỆU
 * Phiên bản: 2.0
 * Ngày tạo: 01/01/2020		Người tạo:
 * -----------------------------------------------------
 * Ngày sửa: 09/04/2020		Người sửa: Nguyễn Công Thuận
 * Nội dung: Cấu trúc lại theo đúng quy định
 * -----------------------------------------------------
 * Ngày sửa: 10/04/2020		Người sửa: Nguyễn Công Thuận
 * Nội dung: Sửa lỗi BUG001,BUG002
 * -----------------------------------------------------
 */

function FormCtrl() {
	var __mapTabMgr;
	this.load = doLoad;	
	var _formMain=new MainFormMgr("divObj1");
	var _tabMgr=[];
	var parentSelf;
	
	function doLoad() {
		$.i18n().locale = (typeof lang !== "undefined") ? lang : "vn";
		_initControl();
		_bindEvent();
	}
	function _initControl(){				
		_formMain.load();
		_tabMgr[0]=new AttrTabMgr();
		_tabMgr[1]=new IndTabMgr();
		_tabMgr[2]=new RuleTabMgr();
		_tabMgr[3]=new AssignTabMgr();
		_tabMgr[4]=new ImportMgr();	
		FormObjData._tabMgr=_tabMgr;
	}
	function _bindEvent(){
		_bindTab();
		$('#btnClose').click(function(){
			$('#divObj1').show();
			$('#divObj2').hide();
		});
		$('#btnEditObj').click(function(){
			LoadingUtil.prototype.showLoading(() => {
				console.log('btnEditObj click');
				for(var i1=0;i1<_tabMgr.length;i1++) {
					_tabMgr[i1].load();
				}
				$('#divObj1').hide();
				$('#divObj2').show();
				_toggleTab("liTabAttr,liTabInd,liTabRule,liTabObjOrgInput",true);
				//_tabMgr[0].setActive(true);
				$('#liTabAttr').find('a').trigger('click');
				_tabMgr[0].showDesign();
				$(".do-nicescroll").getNiceScroll().resize();
			});
		});
		
		$('#btnSave').click(function(){
			var _tabIdAr="liTabAttr,liTabInd,liTabRule,liTabObjOrgInput".split(",");
			$('ul.tabs').find("li.active").each(function(){
				for(var i1=0;i1<_tabIdAr.length;i1++) {
					//console.log('btnSave $(this).id='+$(this).attr('id'));
					var _id=''+$(this).attr("id");
					console.log('btnSave _id='+_id+' _tabIdAr['+i1+']='+_tabIdAr[i1]);
					if(_tabIdAr[i1]==_id && _id != 'liTabObjOrgInput') {
						console.log('btnSave i1='+i1);						
						_tabMgr[i1].doSave();
						break;
					}
					
				}
			});
			
		});	
		$('#btnSaveOrgType').click(function(){
			_tabMgr[3].doSave();
		})
		$('#aGetTemplateAttrInd').click(function(){
			if(FormObjData.activeTabId == 'aTabAttr') {					
				window.location.href = "../xls/parameter/xlsMgr?dataType=attr&tenantId=" + tenant_id;
			}
			if(FormObjData.activeTabId == 'aTabInd') {
				window.location.href = "../xls/parameter/xlsMgr?dataType=ind&tenantId=" + tenant_id + "&allowAddInd=" + FormObjData.jsonObj[0].ALLOW_ADD_IND;
			}
		});		
		$('#btnViewDesginObj2').click(function(){
			var url = 'manager.jsp?func=page/olap/FNC009&obj_id='+FormObjData.obj_id+'&oid='+org_id;
			window.open(url,"xem báo cáo");
		});
		$('#btnDownloadTemplate2').click(function(){
			if(FormObjData.activeTabId == 'aTabAttr') {	
				window.location.href = ctx+"/xlsAttrIndExp?mode=exportAttr&tenant_id="+ tenant_id +"&obj_id="+FormObjData.obj_id;
			}
			if(FormObjData.activeTabId == 'aTabInd') {	
				window.location.href = ctx+"/xlsAttrIndExp?mode=exportInd&tenant_id="+ tenant_id +"&obj_id="+FormObjData.obj_id;
			}
		});
	}
	function _toggleTab(_idList,_flag) {
		var tmp_ar=_idList.split(",");
		$('ul.tabs').find("li").each(function(){
			for(var i1=0;i1<tmp_ar.length;i1++) {
				var _id=tmp_ar[i1];
				//console.log('$(this).id='+$(this).attr('id'))
				if($(this).attr('id') == _id) {
					if(_flag) {
						$(this).show();
					}
					else {
						var hid=$(this.hash);
						var hidL=$('#'+hid.attr("sidebar"));	
						hid.hide();
						hidL.hide();
						$(this).hide();
					}
				}
			}
		});
	}
	function _bindTab() {

		$('ul.tabs').each(function(){
			  // For each set of tabs, we want to keep track of
			  // which tab is active and its associated content
			  var $active, $contentL,$content, $links = $(this).find('a');

			  // If the location.hash matches one of the links, use that as the active tab.
			  // If no match is found, use the first link as the initial active tab.
			  $active = $($links.filter('[href="'+location.hash+'"]')[0] || $links[0]);
			  $active.addClass('active');

			  $content = $($active[0].hash);
			  $contentL=$('#'+$content.attr("sidebar"));
			  // Hide the remaining content
			  $links.not($active).each(function () {
				  var hid=$(this.hash);
				  var hidL=$('#'+hid.attr("sidebar"));
				  hid.hide();
				  hidL.hide();
			  });

			  // Bind the click event handler
			  $(this).on('click', 'a', function(e){
			    // Make the old tab inactive.
			    $active.removeClass('active');
			    $content.hide();
			    $contentL.hide();
			    // Update the variables with the new link and content
			    $active = $(this);
			    FormObjData.activeTabId=$active.attr("id");
			    $content = $(this.hash);
			    $contentL=$('#'+$content.attr("sidebar"));
			    // Make the tab active.
			    $active.addClass('active');
			    $content.show();
			    $contentL.show();
			    //ẩn hiện các nút adv
				$('#aGetInd').hide();
				$('#aGetTemplateAttrInd').hide();
				$('#divImportJS').hide();
				$('#btnDownloadTemplate2').hide();
				$('#btnViewDesginObj2').hide();
				$('#btnSave').hide();
				$('#btnSaveOrgType').hide();
				if(FormObjData.jsonObj != null && FormObjData.jsonObj.length > 0){
					var jsonObj=FormObjData.jsonObj;
					if(jsonObj[0].STATUS == CONST.OBJ_STATUS.INACTIVE){	
						switch (FormObjData.activeTabId) {
							case 'aTabAttr':
								$('#aGetTemplateAttrInd').show();
								$('#divImportJS').show();
								$('#btnDownloadTemplate2').show();
								$('#btnViewDesginObj2').show();
								$('#btnSave').show();
								$('#btnSaveOrgType').hide();
								break;
							case 'aTabInd':
								$('#aGetInd').show();
								$('#aGetTemplateAttrInd').show();
								$('#divImportJS').show();
								$('#btnDownloadTemplate2').show();
								$('#btnViewDesginObj2').show();
								$('#btnSave').show();
								$('#btnSaveOrgType').hide();
								break;
							case 'aTabRule':
								$('#btnViewDesginObj2').show();
								$('#btnSave').show();
								$('#btnSaveOrgType').hide();
								break;
							case 'aTabAssignOrg':
								$('#btnViewDesginObj2').show();
								$('#btnSave').hide();	
								$('#btnSaveOrgType').show();														
								break;
							case 'aTabChonDM':
								$('#btnSave').show();														
								break;
							case 'aTabDaChonDM':
								$('#btnSave').show();														
								break;
						}				
					} else {
						switch (FormObjData.activeTabId) {
							case 'aTabAttr':
							case 'aTabInd':
								$('#aGetTemplateAttrInd').show();
								$('#btnDownloadTemplate2').show();
								break;
						}
						$('#btnViewDesginObj2').show();
					}
				}
			    // Prevent the anchor's default click action			    
			    e.preventDefault();
			  });
			});
	}
	
}