const iconUrl=name=>"url(material/"+name+".svg)";
function optionIcon(text,select){
  if(/bluetooth|藍牙|蓝牙/i.test(text))return "bluetooth";
  if(/usb/i.test(text))return "usb";
  if(/HIDMaestro|VIIPER/.test(text))return "memory";
  if(/English|中文|简体|繁體/.test(text))return "translate";
  if(/auto detect|自動識別|自动识别/i.test(text))return "search";
  if(/Xbox|Pro|DualSense|DualShock|8BitDo|gamepad/i.test(text))return "sports_esports";
  if(main.dataset.page==="3")return "volume_up";
  return "gamepad";
}
let dismissMenu=()=>{};
function openMenu(select){
  if(select.disabled||!select.options.length)return;
  dismissMenu();
  const menu=document.createElement("div");
  menu.className="choice-menu";menu.setAttribute("role","listbox");menu.tabIndex=-1;
  const r=select.getBoundingClientRect();
  const abort=new AbortController(),signal=abort.signal;
  let index=select.selectedIndex,query="",lastKey=0;
  function close(restore=true){
    abort.abort();menu.remove();select.setAttribute("aria-expanded","false");
    dismissMenu=()=>{};
    if(restore && select.isConnected)select.focus({preventScroll:true});
  }
  dismissMenu=close;
  function choose(i){
    close();
    if(i!==select.selectedIndex){
      select.selectedIndex=i;
      select.dispatchEvent(new Event("change",{bubbles:true}));
    }
  }
  function focus(i){
    index=Math.min(Math.max(i,0),menu.children.length-1);
    const current=menu.children[index];
    menu.querySelector(".highlight")?.classList.remove("highlight");
    current.classList.add("highlight");
    menu.setAttribute("aria-activedescendant",current.id);
    current.scrollIntoView({block:"nearest"});
  }
  Array.from(select.options).forEach((opt,i)=>{
    const row=document.createElement("div"),label=document.createElement("span");
    row.id="choice-"+i;row.setAttribute("role","option");
    row.setAttribute("aria-selected",String(i===index));
    row.style.setProperty("--symbol",iconUrl(optionIcon(opt.text,select)));
    label.textContent=opt.text;row.append(label);menu.append(row);
    row.onclick=()=>choose(i);
    row.onpointermove=ev=>{if(ev.pointerType==="mouse" && index!==i)focus(i);};
  });
  document.body.append(menu);
  select.setAttribute("aria-expanded","true");
  menu.style.minWidth=Math.min(innerWidth-24,Math.max(192,r.width))+"px";
  const above=r.top-12,below=innerHeight-r.bottom-12;
  const up=below<menu.offsetHeight && above>below;
  menu.style.maxHeight=Math.min(308,up?above:below)+"px";
  menu.style.left=Math.max(10,Math.min(innerWidth-menu.offsetWidth-10,r.right-menu.offsetWidth))+"px";
  menu.style.top=(up?r.top-menu.offsetHeight-5:r.bottom+5)+"px";
  menu.focus({preventScroll:true});focus(index);
  menu.onkeydown=e=>{
    if(e.key==="Escape")close();
    else if(e.key==="Tab"){close();return;}
    else if(e.key==="Enter"||e.key===" ")choose(index);
    else if(e.key==="ArrowDown")focus(index+1);
    else if(e.key==="ArrowUp")focus(index-1);
    else if(e.key==="Home")focus(0);
    else if(e.key==="End")focus(menu.children.length-1);
    else if(e.key==="PageUp"||e.key==="PageDown")focus(index+(e.key==="PageUp"?-6:6));
    else if(e.key.length===1 && !e.ctrlKey && !e.metaKey){
      query=(Date.now()-lastKey>700?"":query)+e.key.toLowerCase();lastKey=Date.now();
      const idx=Array.from(select.options).findIndex(o=>o.text.toLowerCase().startsWith(query));
      if(idx>=0)focus(idx);
    }else return;
    e.preventDefault();
  };
  document.addEventListener("pointerdown",ev=>{if(!menu.contains(ev.target))close(false);},{capture:true,signal});
  window.addEventListener("resize",()=>close(false),{signal});
  window.addEventListener("blur",()=>close(false),{signal});
  main.addEventListener("scroll",()=>close(false),{signal});
}
function enableMenu(s){
  s.setAttribute("aria-haspopup","listbox");s.setAttribute("aria-expanded","false");
  s.onpointerdown=e=>{if(e.button===0)e.preventDefault();};
  s.onmousedown=e=>{if(e.button===0)e.preventDefault();};
  s.onclick=e=>{e.preventDefault();openMenu(s);};
  s.onkeydown=e=>{
    if(["Enter"," ","ArrowUp","ArrowDown","F4"].includes(e.key)){
      e.preventDefault();openMenu(s);
    }
  };
}
const nav=document.querySelector("nav"), marker=nav.querySelector("i");
const buttons=["sports_esports","vibration","account_tree","tune","folder_open","settings"].map((name,index)=>{
  const button=document.createElement("button"),icon=document.createElement("span");
  icon.className="nav-icon";icon.style.maskImage="url(material/"+name+".svg)";icon.setAttribute("aria-hidden","true");button.append(icon,document.createTextNode(""));
  button.onclick=()=>{
    marker.style.transform="translateY("+button.offsetTop+"px)";
    window.hub.navigate(index);
  };nav.append(button);return button;
});
window.hub.onState(({labels,index,language})=>{
  document.documentElement.lang=language;
  buttons.forEach((button,i)=>{button.lastChild.textContent=labels[i];button.setAttribute("aria-current",index===i?"page":"false");});
  if(buttons[index])marker.style.transform="translateY("+buttons[index].offsetTop+"px)";
});
let currentRevision=0, readings=[], badges=[];
function updateBadge(node,state,label){
  if(node.dataset.state===state && node.lastChild.textContent===label)return;
  node.dataset.state=state;
  node.firstChild.textContent=({ready:"✓",warning:"!",input:"i",idle:"•"})[state];
  node.lastChild.textContent=label;
}
const main=document.querySelector("main");
function render(n){
  if(!n)return document.createDocumentFragment();
  const el=tag=>document.createElement(tag);
  const d=n.data;
  const action=value=>window.hub.action({revision:currentRevision,id:n.id,value});
  let e;
  switch(n.kind){
    case "connectionSteps":
      e=el("ol");e.className="connection-steps";
      for(const {State,Label,Symbol} of n.steps){
        const row=el("li"), icon=el("b");
        row.dataset.state=State;
        if(State==="active")row.setAttribute("aria-current","step");
        icon.setAttribute("aria-hidden","true");icon.textContent=Symbol;
        row.append(icon,document.createTextNode(Label));e.append(row);
      }
      break;
    case "connectionStatus":{
      e=el("div");e.className="connection-status";e.setAttribute("role","status");
      const icon=el("b");icon.setAttribute("aria-hidden","true");e.append(icon,el("span"));
      badges[n.slot]=e;updateBadge(e,n.state,n.label);break;
    }
    case "sticks":
      e=el("div");e.className="sticks";
      for(const side of ["L","R"]){
        const pad=el("div");pad.dataset.side=side;pad.append(el("i"));e.append(pad);
      }
      updateSticks(e,n.values);break;
    case "text":
      e=el("span");if(n.hint){e.className="connection-hint";e.setAttribute("role","status");}e.textContent=n.text;e.style.fontSize=n.size+"px";if(n.bold)e.style.fontWeight="650";readings[n.live]=e;break;
    case "art":{
      e=el("img");
      const local=location.protocol==="file:";
      const path=!local?n.asset:n.asset.startsWith("photos/")?"../artifacts/pad-photos/"+n.asset.slice(7):
        n.asset==="DualSense"||n.asset.startsWith("Pads/")?"../src/ControllerFusion.App/Assets/"+n.asset:n.asset;
      e.alt=n.alt;e.dataset.asset=n.asset;e.src=path+".png";break;
    }
    case "layout":
      e=el("div");e.className=n.columns?"columns":n.horizontal?"row":"stack";
      if(n.advanced)e.classList.add("advanced");if(n.columns)e.dataset.cols=n.columns;
      if(n.columns)e.style.gridTemplateColumns="repeat("+n.columns+", minmax(0,1fr))";
      for(const child of n.children){
        if(!child.node)continue;
        const c=render(child.node);
        if(n.grid && n.columns){c.style.gridColumn=child.col;c.style.gridRow=child.row;}
        e.append(c);
      }
      break;
    case "group":case "card":
      e=el("div");e.className=n.kind;n.children.forEach(c=>e.append(render(c)));break;
    case "Button":
      e=el("button");if(typeof d.content==="string")e.textContent=d.content;else e.append(render(d.content));
      e.className=d.primary?"primary":d.selected?"selected":"";e.onclick=()=>action(null);break;
    case "ComboBox":
      e=el("select");enableMenu(e);d.options.forEach(x=>e.add(new Option(x)));e.selectedIndex=d.value;e.onchange=()=>action(e.selectedIndex);break;
    case "CheckBox":{
      e=el("label");const input=el("input");input.type="checkbox";input.checked=d.value;input.disabled=n.disabled;input.onchange=()=>action(input.checked);e.append(input,document.createTextNode(d.label));break;}
    case "Slider":e=el("input");Object.assign(e,{type:"range",min:d.min,max:d.max,step:d.step,value:d.value});e.oninput=()=>action(Number(e.value));break;
    case "TextBox":e=el(d.readOnly?"textarea":"input");e.value=d.value;e.readOnly=d.readOnly;e.oninput=()=>action(e.value);break;
    default:return document.createDocumentFragment();
  }
  if(n.disabled)e.disabled=true;
  return e;
}
let activePage=-1;
// Sample the Smooth Tabs unit spring (stiffness 540, damping 43).
const springFrames=Array.from({length:25},(_,i)=>{
  const t=i/60,w=Math.sqrt(540-21.5**2);
  return Math.exp(-21.5*t)*(Math.cos(w*t)+21.5/w*Math.sin(w*t));
});
function outputTabs(previous,focusIndex){
  const group=main.querySelector('main[data-page="0"] .columns[data-cols="4"]');
  if(!group)return;
  const options=Array.from(group.children);
  const selected=group.querySelector(":scope > button.selected");
  if(!selected || !options.every(b=>b.matches("button")))return;
  group.classList.add("output-tabs");
  group.setAttribute("role","group");
  const heading=group.previousElementSibling?.querySelector("span");
  if(heading){heading.id="output-heading";group.setAttribute("aria-labelledby",heading.id);}
  options.forEach((b,i)=>{
    b.style.gridColumn=String(i+1);
    b.setAttribute("aria-pressed",String(b===selected));
    if(b===selected)b.onclick=null;
    b.onkeydown=e=>{
      const target={ArrowLeft:(i+3)%4,ArrowRight:(i+1)%4,Home:0,End:3}[e.key];
      if(target!==undefined){e.preventDefault();options[target].focus();}
    };
  });
  const thumb=document.createElement("i");
  thumb.setAttribute("aria-hidden","true");
  thumb.style.gridColumn=String(options.indexOf(selected)+1);
  group.append(thumb);
  options[focusIndex]?.focus({preventScroll:true});
  if(!previous || matchMedia("(prefers-reduced-motion: reduce)").matches)return;
  const dx=previous.left-thumb.getBoundingClientRect().left;
  if(Math.abs(dx)>.5)thumb.animate(springFrames.map(v=>({transform:"translateX("+dx*v+"px)"})),400);
}
window.hub.onState(state=>{
  // The host replaces the whole page. Continue from the current animated position.
  const previous=main.querySelector(".output-tabs > i")?.getBoundingClientRect();
  const focusIndex=previous?[...main.querySelectorAll(".output-tabs > button")].indexOf(document.activeElement):-1;
  dismissMenu(false);main.dataset.page=state.index;
  currentRevision=state.revision;readings=[];badges=[];
  main.replaceChildren(render(state.body));
  if(state.index===0)outputTabs(previous,focusIndex);
  if(activePage!==state.index){main.scrollTop=0;}
  activePage=state.index;
});
function updateSticks(root,v){
  if(root && v)root.querySelectorAll("i").forEach((dot,i)=>{
    dot.style.transform="translate("+v[2*i]*49+"px,"+v[2*i+1]*49+"px)";
  });
}
window.hub.readings(data=>{
  if(data.revision!==currentRevision)return;
  updateSticks(main.querySelector(".sticks"),data.sticks);
  data.badges?.forEach((b,i)=>{if(badges[i])updateBadge(badges[i],b.state,b.label);});
  data.text.forEach((value,i)=>{if(readings[i] && readings[i].textContent!==value)readings[i].textContent=value;});
});
