; (function (window, $, undefined) {
    ; (function () {
        var __templates = {
            baseTemplate: '' +
                '<div class="datapicker">' +
                '<i class="datapicker--pointer"></i>' +
                '<nav class="datapicker--nav"></nav>' +
                '<div class="datapicker--content"></div>' +
                '</div>',
            NavView: '' +
                '<div class="datapicker--nav-action" data-action="prev">#{prevHtml}</div>' +
                '<div class="datapicker--nav-title">#{title}</div>' +
                '<div class="datapicker--nav-action" data-action="close">#{nextHtml}</div>',
            buttonsContainerTemplate: '<div class="datapicker--buttons"></div>',
            button: '<span class="datapicker--button" data-action="#{action}">#{label}</span>',
            BodyView: '' +
                '<div class="datapicker--days datapicker--body">' +
                '<div class="datapicker--cells datapicker--form-content"></div>' +
                '<div class="datapicker--form-button"></div>' +
                '</div>'

        };

        var pluginName = 'comboTree',
            autoInitSelector = '.datapicker-here',
            $body, $datapickersContainer,
            containerBuilt = false,
            defaults = {
                classes: '',
                inline: false,
                language: 'vn',
                keyboardNav: true,
                position: 'bottom left',
                offset: 12,
                view: 'BodyView',
                acceptButton: false,
                cancelButton: true,
                showEvent: 'focus',
                autoClose: false,
                // navigation
                prevHtml: '<svg><path d="M 17,12 l -5,5 l 5,5"></path></svg>',
                //nextHtml: '<svg><path d="M 14,12 l 5,5 l -5,5"></path></svg>',
                nextHtml: '<svg viewbox="0 0 40 40"><path class="close-x" d="M 10,10 L 30,30 M 30,10 L 10,30" /></svg>'
            },
            hotKeys = {
                'ctrlRight': [17, 39],
                'ctrlUp': [17, 38],
                'ctrlLeft': [17, 37],
                'ctrlDown': [17, 40],
                'shiftRight': [16, 39],
                'shiftUp': [16, 38],
                'shiftLeft': [16, 37],
                'shiftDown': [16, 40],
                'altUp': [18, 38],
                'altRight': [18, 39],
                'altLeft': [18, 37],
                'altDown': [18, 40],
                'ctrlShiftUp': [16, 17, 38]
            },
            dataPicker;

        var DataPicker = function (el, options) {
            console.log('DataPicker 111---------------------');
            this.el = el;
            this.$el = $(el);
            this.containerId = $(el).attr('id');
            //        console.log('this.containerId='+this.containerId);
            this.opts = $.extend(true, {}, defaults, options, this.$el.data());
            if ($body == undefined) {
                $body = $('body');
            }

            if (this.el.nodeName == 'INPUT') {
                this.elIsInput = true;
            }

            this.inited = false;
            this.visible = false;
            this.silent = false; // Need to prevent unnecessary rendering

            this.currentView = this.opts.view;
            this.selectedValues = [];
            this.views = {};
            this.keys = [];
            //this.setValue=function(_val) {};
            this.init()
        };

        dataPicker = DataPicker;

        dataPicker.prototype = {
            init: function () {

                if (!containerBuilt && !this.opts.inline && this.elIsInput) {
                    this._buildDataPickersContainer();
                }
                else {
                    this.destroy();
                }

                this._defineLocale(this.opts.language);
                this._buildBaseHtml();
                console.log('_buildBaseHtml after');
                if (this.elIsInput) {
                    this.$el.parent().append('<span class="input-group-addon" id="' + this.containerId + '_cavetBtn"><span class="fa-angle-down fa bold"></span></span>');
                    if (!this.opts.inline) {
                        // Set extra classes for proper transitions
                        this._setPositionClasses(this.opts.position);
                        this._bindEvents()
                    }
                    if (this.opts.keyboardNav) {
                        this._bindKeyboardEvents();
                    }
                    this.$dataPicker.on('mousedown', this._onMouseDownDataPicker.bind(this));
                    this.$dataPicker.on('mouseup', this._onMouseUpDataPicker.bind(this));
                }

                if (this.opts.classes) {
                    this.$dataPicker.addClass(this.opts.classes)
                }

                this.views[this.currentView] = new this.BodyView(this, this.currentView, this.opts);
                this.views[this.currentView].show();
                this.nav = new this.NavView(this, this.opts);
                this.view = this.currentView;

                //this.$dataPicker.on('mouseenter', '.datapicker--cell', this._onMouseEnterCell.bind(this));
                //this.$dataPicker.on('mouseleave', '.datapicker--cell', this._onMouseLeaveCell.bind(this));

                this.inited = true;
            },

            _bindEvents: function () {
                $("#" + this.containerId + "_cavetBtn").on("click", this._onShowEvent.bind(this));
                this.$el.on(this.opts.showEvent + '.adp', this._onShowEvent.bind(this));
                this.$el.on('mouseup.adp', this._onMouseUpEl.bind(this));
                this.$el.on('blur.adp', this._onBlur.bind(this));
                this.$el.on('keyup.adp', this._onKeyUpGeneral.bind(this));
                $(window).on('resize.adp', this._onResize.bind(this));
                $('body').on('mouseup.adp', this._onMouseUpBody.bind(this));
            },

            _bindKeyboardEvents: function () {
                this.$el.on('keydown.adp', this._onKeyDown.bind(this));
                this.$el.on('keyup.adp', this._onKeyUp.bind(this));
                this.$el.on('hotKey.adp', this._onHotKey.bind(this));
            },
            _defineLocale: function (lang) {
                if (typeof lang == 'string') {
                    this.loc = $.fn[pluginName].language[lang];
                    if (!this.loc) {
                        console.warn('Can\'t find language "' + lang + '" in Datepicker.language, will use "vn" instead');
                        this.loc = $.extend(true, {}, $.fn[pluginName].language.vn)
                    }
                    this.loc = $.extend(true, {}, $.fn[pluginName].language.vn, $.fn[pluginName].language[lang])
                } else {
                    this.loc = $.extend(true, {}, $.fn[pluginName].language.vn, lang)
                }
            },

            _buildDataPickersContainer: function () {
                console.log('_buildDataPickersContainer');
                containerBuilt = true;
                $body.append('<div class="datapickers-container  select-custom-tree " id="dataPickers-container"></div>');
                $dataPickersContainer = $('#dataPickers-container');
            },

            _buildBaseHtml: function () {
                var $appendTarget,
                    $inline = $('<div class="datapicker-inline">');

                if (this.el.nodeName == 'INPUT') {
                    if (!this.opts.inline) {
                        $appendTarget = $dataPickersContainer;
                    } else {
                        $appendTarget = $inline.insertAfter(this.$el)
                    }
                } else {
                    $appendTarget = $inline.appendTo(this.$el)
                }

                this.$dataPicker = $(__templates.baseTemplate).appendTo($appendTarget);
                this.$content = $('.datapicker--content', this.$dataPicker);
                this.$nav = $('.datapicker--nav', this.$dataPicker);
            },
            clear: function () {
                this.views[this.currentView]._render();
                this._setInputValue();
            },

            _setInputValue: function () {
                var _this = this,
                    opts = _this.opts,
                    value = _this.selectedValues;
                value = value.join('-');

                this.$el.val(value)
            },

            _getDimensions: function ($el) {
                var offset = $el.offset();

                return {
                    width: $el.outerWidth(),
                    height: $el.outerHeight(),
                    left: offset.left,
                    top: offset.top
                }
            },

            _setPositionClasses: function (pos) {

                pos = pos.split(' ');
                var main = pos[0],
                    sec = pos[1],
                    classes = 'datapicker -' + main + '-' + sec + '- -from-' + main + '-';

                if (this.visible) classes += ' active';

                this.$dataPicker
                    .removeAttr('class')
                    .addClass(classes);
            },

            setPosition: function (position) {
                position = position || this.opts.position;

                var dims = this._getDimensions(this.$el),
                    selfDims = this._getDimensions(this.$dataPicker),
                    pos = position.split(' '),
                    top, left,
                    offset = this.opts.offset,
                    main = pos[0],
                    secondary = pos[1];

                switch (main) {
                    case 'top':
                        top = dims.top - selfDims.height - offset;
                        break;
                    case 'right':
                        left = dims.left + dims.width + offset;
                        break;
                    case 'bottom':
                        top = dims.top + dims.height + offset;
                        break;
                    case 'left':
                        left = dims.left - selfDims.width - offset;
                        break;
                }

                switch (secondary) {
                    case 'top':
                        top = dims.top;
                        break;
                    case 'right':
                        left = dims.left + dims.width - selfDims.width;
                        break;
                    case 'bottom':
                        top = dims.top + dims.height - selfDims.height;
                        break;
                    case 'left':
                        left = dims.left;
                        break;
                    case 'center':
                        if (/left|right/.test(main)) {
                            top = dims.top + dims.height / 2 - selfDims.height / 2;
                        } else {
                            left = dims.left + dims.width / 2 - selfDims.width / 2;
                        }
                }

                this.$dataPicker
                    .css({
                        left: left,
                        top: top
                    })
            },
            setValue: function (_val) {
                var _self = this;
                console.log('-----this.containerId=' + this.containerId + ' setValue ' + _val + ' ctn.id=' + $('#' + _self.containerId + '_inner').attr("id"));

                $('#' + _self.containerId + '_inner a[action=item-select][data=' + _val + ']').each(function () {
                    console.log('found ' + $(this).attr("data"));
                    $(this).trigger('click');
                });

            },
            show: function () {
                this.setPosition(this.opts.position);
                this.$dataPicker.addClass('active');
                this.visible = true;
            },

            hide: function () {
                this.$dataPicker
                    .removeClass('active')
                    .css({
                        left: '-100000px'
                    });

                this.focused = '';
                this.keys = [];

                this.inFocus = false;
                this.visible = false;
                this.$el.blur();
            },

            _registerKey: function (key) {
                var exists = this.keys.some(function (curKey) {
                    return curKey == key;
                });

                if (!exists) {
                    this.keys.push(key)
                }
            },

            _unRegisterKey: function (key) {
                var index = this.keys.indexOf(key);

                this.keys.splice(index, 1);
            },

            _isHotKeyPressed: function () {
                var currentHotKey,
                    found = false,
                    _this = this,
                    pressedKeys = this.keys.sort();

                for (var hotKey in hotKeys) {
                    currentHotKey = hotKeys[hotKey];
                    if (pressedKeys.length != currentHotKey.length) continue;

                    if (currentHotKey.every(function (key, i) { return key == pressedKeys[i] })) {
                        _this._trigger('hotKey', hotKey);
                        found = true;
                    }
                }

                return found;
            },

            _trigger: function (event, args) {
                this.$el.trigger(event, args)
            },

            destroy: function () {
                var _this = this;
                _this.$el
                    .off('.adp')
                    .data('dataPicker', '');

                _this.selectedValues = [];
                _this.focused = '';
                _this.views = {};
                _this.keys = [];

                if (_this.opts.inline || !_this.elIsInput) {
                    if (_this.$dataPicker)
                        _this.$dataPicker.closest('.datapicker-inline').remove();
                } else {
                    if (_this.$dataPicker)
                        _this.$dataPicker.remove();
                }
            },

            _onShowEvent: function (e) {
                console.log('_onShowEvent');
                if (!this.visible) {
                    this.show();
                }
            },

            _onBlur: function () {
                if (!this.inFocus && this.visible) {
                    this.hide();
                }
            },

            _onMouseDownDataPicker: function (e) {
                this.inFocus = true;
            },

            _onMouseUpDataPicker: function (e) {
                this.inFocus = false;
                e.originalEvent.inFocus = true;
                //this.$el.focus();
            },

            _onKeyUpGeneral: function (e) {
                var val = this.$el.val();

                if (!val) {
                    this.clear();
                }
            },

            _onResize: function () {
                if (this.visible) {
                    this.setPosition();
                }
            },

            _onMouseUpBody: function (e) {
                if (e.originalEvent.inFocus) return;

                if (this.visible && !this.inFocus) {
                    this.hide();
                }
            },

            _onMouseUpEl: function (e) {
                e.originalEvent.inFocus = true;
                setTimeout(this._onKeyUpGeneral.bind(this), 4);
            },
            _onKeyDown: function (e) {
                var code = e.which;
                this._registerKey(code);
                // Esc
                if (code == 27) {
                    this.hide();
                }
            },

            _onKeyUp: function (e) {
                var code = e.which;
                this._unRegisterKey(code);
            },

            _onHotKey: function (e, hotKey) {
                this._handleHotKey(hotKey);
            },
            close: function () {
                this.hide();
            },
            accept: function () {
                var _self = this;
                var _text = $('#' + _self.containerId + 'adp_txtDIACHI').val();
                var _code = $('#' + _self.containerId + 'adp_txtDIACHI').attr('code');
                //        	console.log('accept _code='+_code);
                this.$el.val(_text);
                this.$el.attr("code", _code);
                this.hide();
            },

            cancel: function () {
                this.hide();
            },
            template: function (str, data) {
                return str.replace(/#\{([\w]+)\}/g, function (source, match) {
                    if (data[match] || data[match] === 0) {
                        return data[match]
                    }
                });
            }
            //--------------------------------------------------------------------------------------------------------------------
            , NavView: function (d, opts) {
                this.d = d;
                this.opts = opts;

                this.$buttonsContainer = '';
                this.init = function () {
                    this._buildBaseHtml();
                    this._bindEvents();
                };

                this._bindEvents = function () {
                    this.d.$nav.on('click', '.datapicker--nav-action', $.proxy(this._onClickNavButton, this));
                    this.d.$dataPicker.on('click', '.datapicker--button', $.proxy(this._onClickNavButton, this));
                };

                this._buildBaseHtml = function () {
                    this._render();
                    this._addButtonsIfNeed();
                };

                this._addButtonsIfNeed = function () {
                    if (this.opts.acceptButton) {
                        this._addButton('accept')
                    }
                    if (this.opts.cancelButton) {
                        this._addButton('cancel')
                    }
                };

                this._render = function () {
                    var title = this._getTitle(this.d.currentDate),
                        html = this.d.template(__templates.NavView, $.extend({ title: title }, this.opts));
                    this.d.$nav.html(html);
                    //this.setNavStatus();
                };

                this._getTitle = function () {
                    return this.d.opts.title;
                };

                this._addButton = function (type) {
                    if (!this.$buttonsContainer.length) {
                        this._addButtonsContainer();
                    }

                    var data = {
                        action: type,
                        label: this.d.loc[type]
                    },
                        html = this.d.template(__templates.button, data);

                    if ($('[data-action=' + type + ']', this.$buttonsContainer).length) return;
                    this.$buttonsContainer.append(html);
                };

                this._addButtonsContainer = function () {
                    this.d.$dataPicker.append(__templates.buttonsContainerTemplate);
                    this.$buttonsContainer = $('.datapicker--buttons', this.d.$dataPicker);
                };

                this._onClickNavButton = function (e) {
                    var $el = $(e.target).closest('[data-action]'),
                        action = $el.data('action');

                    this.d[action]();
                };
                this.init();
            }
            //--------------------------------------------------------------------------------------------------------------------
            , BodyView: function (d, type, opts) {
                this.d = d;
                //            console.log('this.d.containerId='+this.d.containerId);
                this.containerId = d.containerId;
                this.type = type;
                this.opts = opts;
                this.init = function () {
                    console.log('dataPicker.Body init');
                    this._buildBaseHtml();
                    console.log('dataPicker.Body _render');
                    this._render();
                };
                
                this._bindEvents = function () {
                    //this.$el.on('click', '.datapicker--cell', $.proxy(this._onClickCell, this));
                    var _self = this;
                    /*
                    $('#'+_self.containerId+'_tree').fancytree({click: function(event, data){
                        _self.d.opts.onClick(data.node.key, data.node);
                        _self.d.hide();
                    }});
                    $('#'+_self.containerId+'_tree').fancytree({renderNode: function(event, data){
                        if(_self.d.opts.renderNode)
                            _self.d.opts.renderNode(event, data);
                    }});
                    */

                    //$('#'+_self.containerId+'_inner a[action=item-select]:first-child').trigger('click');

                    $('#' + _self.containerId + '_search').keyup(function (e) {

                        var _search = $(this).val();

                        if (_self.d.opts.sql_search) {
                            var keycode = (e.keyCode ? e.keyCode : e.which);
                            if (keycode == 13) {
                                console.log(_self.containerId + '_search keyup:' + _search);
                                _self._searchTree(_search);
                                $('#' + _self.containerId + '_inner a[action=item-select]').on('click', function () {
                                    console.log('' + _self.containerId + ' click');
                                    var _opt = _self._formOpt;
                                    var _id = $(this).attr('data');
                                    var _pid = $(this).attr('parent');
                                    console.log('' + _self.containerId + ' click AT data=' + _id);
                                    _self.d.opts.onClick(_id, { key: _id, title: $(this).text(), parent: _pid });
                                    _self.d.hide();
                                    //viewAttr(attr_id);
                                });
                            }

                        } else {

                            //_search.replace(/([.?*+^$[\]\\(){}|-])/g, "\\$1");//_escapeRegex
                            $('#' + _self.containerId + '_inner ul>li>a[action=item-select]').each(function () {
                                $(this).hide();//hide all item
                            });
                            $('#' + _self.containerId + '_inner ul>li>a[action=item-select]:contains("' + _search + '")').each(function () {
                                var _text = $(this).text();
                                console.log(_self.containerId + '_search found=' + _text);
                                var _pid = $(this).attr("parent");
                                while (_pid != '0') {
                                    $('#' + _self.containerId + '_inner ul>li>a[action=item-select][data="' + _pid + '"]').each(function () {
                                        $(this).show();
                                        _pid = $(this).attr("parent");
                                    });
                                }
                                $(this).show();
                            });
                        }

                    });
                    $('#' + _self.containerId + '_inner a[action=item-select]').on('click', function () {
                        console.log('' + _self.containerId + ' click');
                        var _opt = _self._formOpt;
                        var _id = $(this).attr('data');
                        var _pid = $(this).attr('parent');
                        console.log('' + _self.containerId + ' click AT data=' + _id);
                        _self.d.opts.onClick(_id, { key: _id, title: $(this).text(), parent: _pid });
                        _self.d.hide();
                        //viewAttr(attr_id);
                    });
                    $('#' + _self.containerId + '_all').on('click', function () {
                        _self.d.opts.onClick(-1, { key: -1, title: 'Tất cả', parent: -1 });
                        _self.d.hide();
                        //viewAttr(attr_id);
                    });

                };

                this._buildBaseHtml = function () {
                    this.$el = $(__templates[this.type]).appendTo(this.d.$content);
                    this.$formButtons = $('.datapicker--form-button', this.$el);
                    this.$formContents = $('.datapicker--form-content', this.$el);
                };

                this._getFormButtonHtml = function () {
                    var html = '<div class="datapicker--day-name"></div>';
                    return html;
                };
                this._searchTree = function (_search) {
                    var _self = this;
                    var sql = this.d.opts.sql_search;
                    //sql = "SQL:SELECT KEY, PARENT, TITLE FROM(SELECT ORG_ID KEY,NVL(PARENT_ID,0) PARENT,ORG_NAME TITLE FROM OLAP_COM.ORG_ORGANIZATION) START WITH KEY=[0] CONNECT BY PRIOR KEY=PARENT";
                    //var sql_par=RSUtil.buildParam("",[this.d.opts.rootId]);
                    var sql_par = JSON.parse(JSON.stringify(d.opts.sql_par));
                    //sql_par.push({ "name": "[1]", "value": "%" + _search.toUpperCase() + "%" });
                    /*
                    var type = d.opts.type;

                    var jsonData;
                    if (type == "prc") {
                        jsonData = jsonrpc.AjaxJson.ajaxCALL_SP_O(sql, sql_par)
                    }
                    else
                        jsonData = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sql, sql_par));
                    var _html = '';
                    /*
                    var _treeOpt={
                            "fields":{"id":"key","parentid":"parent","text":"title","icon":""},
                            "parent_icon": "files_folder-14",
                            "child_icon": "files_single-content-02",
                            "parent": [],
                            "child": []
                            ,"_type":"tree"
                            ,"selAll":false
                        };
                    */
                    var _treeOpt = {
                        "action": [
                            
                        ],
                        "fields":d.opts.fields,
                        _type: 'tree',
                        _selAll: false,
                        _maxLevel: 1,
                        sqlTree: this.d.opts.sql,

                        sqlSearch: this.d.opts.sql_search,
                        pathField: 'ORG_PATH',
                        extraFields: 'acttype,icon',
                        startWith: this.d.opts.startWith != undefined ? this.d.opts.startWith : 0, 
                        par: []
                    }
                    var _treeMgr = new TreeMgr(_self.containerId + '_inner', _treeOpt);
                    //var _par = RSUtil.buildParam("", [tenant_id]);
                    _treeMgr.setOption({ _maxLevel: 2, par: sql_par });
                    _treeMgr.load(_search.trim().toUpperCase(), _treeOpt.startWith, 0);
                    //var _treeData = TreeUtil._makeTree({ id: "key", parentid: "parent"}, jsonData);
                    //console.log('comboTree_loadTree_treeData='+JSON.stringify(_treeData));
                    // _treeMgr.build(_treeData);
                    //TreeUtil.load(_self.containerId+'_tree',jsonData,true);
                    
                };
                this._loadTree = function () {
                    var _self = this;
                    var sql = this.d.opts.sql;
                    //sql = "SQL:SELECT KEY, PARENT, TITLE FROM(SELECT ORG_ID KEY,NVL(PARENT_ID,0) PARENT,ORG_NAME TITLE FROM OLAP_COM.ORG_ORGANIZATION) START WITH KEY=[0] CONNECT BY PRIOR KEY=PARENT";
                    //var sql_par=RSUtil.buildParam("",[this.d.opts.rootId]);
                    var sql_par = d.opts.sql_par;
                    /*
                    var type = d.opts.type;
                    var jsonData;
                    if (type == "prc") {
                        jsonData = jsonrpc.AjaxJson.ajaxCALL_SP_O(sql, sql_par)
                    }
                    else
                        jsonData = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(sql, sql_par));
                    var _html = '';
                    */
                    var _treeOpt = {
                        "action": [
                            
                        ],
                        "fields":d.opts.fields,
                        _type: 'tree',
                        _selAll: false,
                        _maxLevel: 1,
                        sqlTree: this.d.opts.sql,

                        sqlSearch: this.d.opts.sql,
                        pathField: 'ORG_PATH',
                        extraFields: 'acttype,icon',
                        startWith: this.d.opts.startWith != undefined ? this.d.opts.startWith : 0, 
                        par: []
                    }
                    var _treeMgr = new TreeMgr(_self.containerId + '_inner', _treeOpt,_self);
                    _treeMgr.setOption({ _maxLevel: 2, par: d.opts.sql_par });
                    _treeMgr.load('', _treeOpt.startWith, 0);
                    //var _treeData = TreeUtil._makeTree({ id: "key", parentid: "parent" }, jsonData);
                    //console.log('comboTree_loadTree_treeData='+JSON.stringify(_treeData));
                    //_treeMgr.build(_treeData);
                    //TreeUtil.load(_self.containerId+'_tree',jsonData,true);
                    _treeMgr.onClick = function () {
                        console.log(this._parent.containerId);
                        _self = this._parent;
                        $('#' + _self.containerId + '_inner a[action=item-select]').on('click', function () {
                            console.log('' + _self.containerId + ' click');
                            var _opt = _self._formOpt;
                            var _id = $(this).attr('data');
                            var _pid = $(this).attr('parent');
                            console.log('' + _self.containerId + ' click AT data=' + _id);
                            _self.d.opts.onClick(_id, { key: _id, title: $(this).text(), parent: _pid });
                            _self.d.hide();
                            //viewAttr(attr_id);
                        });
                    }
                };
                this._getFormContentHtml = function () {
                    var _self = this;
                    var _html = '';//'<div class="datapicker--day-nam' + '"></div>';
                    _html += '<div id="' + this.containerId + '_tree" style="width: 100%;max-height:300px; display: block;overflow:auto;position:relative;" class="">';
                    _html += '<div class="input-icon-left"><input type="text" id="' + this.containerId + '_search" placeholder="Tìm kiếm..." class="treebox_search form-control"><span class="icon fa fa-search"></span><button class="btn btn-third" id="' + this.containerId + '_all">Chọn tất cả</button></div>';
                    
                    _html += '<div id="' + this.containerId + '_inner"></div>';
                    _html += '</div>';
                    return _html;
                };
                this._renderTypes = {
                    BodyView: function () {
                        var _self = this;
                        var _buttons = this._getFormButtonHtml(),//this.d.loc.firstDay
                            _contents = this._getFormContentHtml();//this.d.currentDate

                        this.$formContents.html(_contents);
                        this.$formButtons.html(_buttons);
                        //this.d.treeObj=TreeUtil.init(_self.containerId+'_tree',false);
                        this._loadTree();
                        this._bindEvents();
                    }
                };

                this._render = function () {
                    this._renderTypes[this.type].bind(this)();
                };

                this.show = function () {
                    this.$el.addClass('active');
                    this.acitve = true;
                };

                this.hide = function () {
                    this.$el.removeClass('active');
                    this.active = false;
                };
                this.init();
            }

        };

        //  Utils

        // -------------------------------------------------



        $.fn.comboTree = function (options) {
            console.log('build comboTree');
            return this.each(function () {
                console.log('comboTree 1');
                /**/
                if (!$.data(this, pluginName)) {
                    console.log('comboTree 2');
                    $.data(this, pluginName,
                        new DataPicker(this, options));
                } else {
                    console.log('comboTree 3');
                    var _this = $.data(this, pluginName);
                    _this.opts = $.extend(true, _this.opts, options);
                    console.log( _this);
                    _this.clear();
                    //this._render();
                }

                /*
                if (!$(this).data(pluginName)) {
                    console.log('comboTree 2');
                    $(this).data(pluginName,new DataPicker( this, options ));
                    //$.data(this,  pluginName, new DataPicker( this, options ));
                } else {
                    console.log('comboTree 3');
                    var _this = $(this).data(pluginName);
                    _this.opts = $.extend(true, _this.opts, options);
                    //console.log('comboTree _this.id='+JSON.stringify(_this));
                    _this.setValue('12');
                    //_this.update();
                }
                */
            });
        };

        $.fn.comboTree.Constructor = DataPicker;
        $.fn.comboTree.language = {
            vn: {
                accept: 'Đồng ý',
                cancel: 'Hủy bỏ'
            }
        };
        $(function () {
            $(autoInitSelector).comboTree();
        })

    })();


})(window, jQuery);