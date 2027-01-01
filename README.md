<p align="center">
  <img src="imagenes/portada.png" alt="Vitral Dock: el escritorio de Windows 11, todo de vidrio" width="100%">
</p>

<p align="center">
  <a href="https://github.com/solucionesentunegociogroup/vitral-dock/releases/latest"><img src="https://img.shields.io/github/v/release/solucionesentunegociogroup/vitral-dock?style=for-the-badge&label=versi%C3%B3n&color=6246b8" alt="Última versión"></a>
  <img src="https://img.shields.io/badge/Windows-11-3f6bd8?style=for-the-badge" alt="Windows 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licencia-MIT-35b090?style=for-the-badge" alt="Licencia MIT"></a>
  <img src="https://img.shields.io/badge/precio-gratis-d0608f?style=for-the-badge" alt="Gratis">
</p>

<h3 align="center">
  <a href="https://github.com/solucionesentunegociogroup/vitral-dock/releases/latest">⬇️ Descargar Vitral Dock</a>
</h3>

<p align="center">
  <a href="#qué-trae">Qué trae</a> ·
  <a href="#instalar-y-quitar">Instalar</a> ·
  <a href="#atajos-para-empezar">Atajos</a> ·
  <a href="#privacidad">Privacidad</a> ·
  <a href="#guía-completa">Guía completa</a> ·
  <a href="#english">English</a>
</p>

Un dock de vidrio para Windows 11 que sustituye la barra de tareas mientras está abierto; al cerrarlo, la barra vuelve. Es un solo programa, con código propio. Creado por **Soluciones en tu Negocio**.

## Qué trae

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="imagenes/aplicaciones.png" alt="Panel de aplicaciones">
      <h4>🚀 Tus aplicaciones</h4>
      Pulsa la tecla Windows y escribe. Las que fijas y las que más usas, arriba; el resto, por categorías.
    </td>
    <td width="50%" valign="top">
      <img src="imagenes/ventanas.png" alt="Todas las ventanas abiertas">
      <h4>🪟 Todas tus ventanas</h4>
      Míralas a la vez y en vivo, o llévalas a un borde para colocarlas en mitades, tercios o cuartos.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <img src="imagenes/control.png" alt="Centro de control y widgets en tema oscuro">
      <h4>🎛️ Centro de control y widgets</h4>
      Wi-Fi, Bluetooth, sonido y brillo a mano. En el escritorio, reloj, tiempo, pendientes y más.
    </td>
    <td valign="top">
      <img src="imagenes/vidrio.png" alt="Ajustes del vidrio">
      <h4>💎 El vidrio, a tu gusto</h4>
      Cinco tipos de vidrio, con su color, transparencia, desenfoque y borde. Tema claro, oscuro o automático.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <img src="imagenes/portal.png" alt="El Portal recibiendo una foto del teléfono">
      <h4>🌀 El Portal</h4>
      Pasa fotos, archivos y textos entre el móvil y el equipo con un código QR, sin instalar nada en el teléfono.
    </td>
    <td valign="top">
      <img src="imagenes/musica.png" alt="Panel de música con la letra de la canción">
      <h4>🎵 Música</h4>
      Lo que suena, en la barra de arriba: carátula, controles y, si la enciendes, la letra a su ritmo.
    </td>
  </tr>
  <tr>
    <td valign="top">
      <img src="imagenes/calendario.png" alt="Calendario y notificaciones">
      <h4>🔔 Calendario y avisos</h4>
      Tus citas y las notificaciones en un mismo panel. Los avisos emergentes también son de vidrio.
    </td>
    <td valign="top">
      <img src="imagenes/menus.png" alt="Menús de la barra superior">
      <h4>📋 Barra de menús</h4>
      Los menús de la aplicación que tienes delante, siempre arriba, junto a la hora y el estado del equipo.
    </td>
  </tr>
</table>

Y además: recortar la pantalla, historial del portapapeles, vista rápida de archivos, temporizador, carpetas en el dock, volumen por aplicación y un dock en cada pantalla.

<sub>Las imágenes son de una demostración: los nombres, los avisos y los archivos son inventados.</sub>

## Instalar y quitar

Descárgalo de la [última versión](https://github.com/solucionesentunegociogroup/vitral-dock/releases/latest).
`VitralDock-Instalar.exe` lo instala solo para tu usuario, sin permisos de administrador, en `%LOCALAPPDATA%\Programs\Vitral Dock`.
Avisa cuando hay una versión nueva y se actualiza con un clic, sin perder tus ajustes; también puedes ejecutar a mano un instalador más nuevo. Para quitarlo, usa **Configuración > Aplicaciones instaladas**;
antes de borrar nada cierra el dock y devuelve la barra de tareas. No tiene firma digital, así que Windows puede avisar de
«editor desconocido».

Sin ventana: `--silencioso`, con `--inicio`, `--escritorio` y `--abrir` si los quieres. Para quitarlo: `--desinstalar --silencioso`,
y `--borrar-ajustes` para no dejar nada.

### Si la barra de tareas no volviera

Un segundo proceso `VitralDock.exe` la devuelve aunque el dock falle, y vuelve a abrir el dock si llevaba más de un minuto en marcha. Si cerraras los dos a la fuerza, ejecuta
`VitralDock.exe --recuperar` o reinicia el Explorador de Windows.

## Atajos para empezar

| Pulsa | Y sale |
|---|---|
| <kbd>Windows</kbd> | Tus aplicaciones |
| <kbd>Windows</kbd> + <kbd>Tab</kbd> | Todas las ventanas |
| <kbd>Alt</kbd> + <kbd>Espacio</kbd> | Búsqueda de aplicaciones, archivos y cuentas |
| <kbd>Windows</kbd> + <kbd>A</kbd> | Centro de control |
| <kbd>Windows</kbd> + <kbd>N</kbd> | Calendario y notificaciones |
| <kbd>Windows</kbd> + <kbd>V</kbd> | Historial del portapapeles |
| <kbd>Windows</kbd> + <kbd>Mayús</kbd> + <kbd>S</kbd> | Recortar la pantalla |
| <kbd>Espacio</kbd> sobre un archivo | Vista rápida |

Para cambiar cualquier cosa, abre **Ajustes** desde el logo de la barra de arriba.

## Privacidad

- No hay cuentas, anuncios ni estadísticas de uso.
- Una vez al día pregunta a GitHub si hay una versión nueva, sin mandar datos tuyos. Se apaga en **Ajustes > General**.
- Solo consulta internet para tres cosas más, y las eliges tú: buscar en la web, el tiempo de tu ciudad y la letra de las canciones.
- El Portal funciona dentro de tu red y solo mientras está abierto. Los archivos viajan sin cifrar, así que no lo uses en una red pública.

El detalle está en la guía, en «Tus datos y los archivos que guarda».

## Guía completa

<details>
<summary><b>Todo lo que puedes hacer</b></summary>

| Acción | Qué hace |
|---|---|
| Tecla Windows, o el icono de Inicio | Buscador y panel de vidrio con tus aplicaciones. Arriba, las que fijas y las que más usas; debajo, todas. Escribe para buscar (valen las iniciales y alguna letra mal), flechas e Intro para abrir, Esc para cerrar |
| Clic en una categoría del panel | Enseña solo esas; otro clic vuelve a todas. La rueda encima de ellas las pasa de lado |
| Clic derecho en una aplicación del panel | Fijarla en la primera fila, dejarla en el dock, cambiarla de categoría o crear una, ocultarla, abrir como administrador, ver su carpeta o desinstalar |
| Botón de los tres puntos | Cuadrícula o lista, aplicaciones ocultas, ajustes, bloquear, suspender, reiniciar y apagar |
| `Windows + A`, `Windows + N`, `Windows + S` o `Q` | Centro de control, calendario con notificaciones y búsqueda |
| Centro de control > Más | Modo avión, luz nocturna con calidez, No molestar y mantener el equipo despierto |
| Ajustes de Vitral Dock | Ventana flotante por secciones; flechas arriba y abajo para cambiar de sección |
| Barra superior | Menús de la aplicación activa, Archivo, Edición, Ver, Ir y Ventana; con uno abierto, pasa el ratón o usa las flechas para ir a otro. A la derecha: modos encendidos, estado, búsqueda y hora |
| Clic en la hora | Calendario y notificaciones; clic en una abre su aplicación, × la borra. Un punto azul avisa de las nuevas |
| Ajustes > Dock > Tamaño | Cambia el tamaño del dock con un control deslizante |
| Arrastrar una ventana a un borde | Guía de vidrio. Lados: mitades. Esquinas: cuartos. Arriba: toda la pantalla. Abajo: tercios, o dos si pasas de uno al de al lado. Al sacarla recupera su tamaño |
| `Windows + Mayús + S` o `Impr Pant` | Recorta la pantalla: una zona (ajustable con los puntos), una ventana entera aunque esté tapada, o toda la pantalla. Intro o Ctrl + C copia, Ctrl + S guarda en la carpeta de capturas de Windows, Esc vuelve atrás |
| `Windows + P` | Elige cómo usar una segunda pantalla: solo esta, duplicar, extender o solo la segunda. Flechas e Intro, o clic |
| Teclas de volumen | Indicador de vidrio bajo la barra superior, que también se arrastra. Con Ctrl cambian el brillo del monitor |
| Aviso emergente | Sale bajo la barra superior; clic para abrir su aplicación, × para quitarlo de ahí. Con el ratón encima no se va |
| `Windows + Tab`, o menú Ventana > Ver todas las ventanas | Todas las ventanas abiertas a la vez, en vivo; las minimizadas, abajo. Clic o flechas e Intro para ir a una, × o Supr para cerrarla, Esc para volver |
| `Windows + V` | Historial del portapapeles: textos, imágenes y archivos. Escribe para buscar, Intro o clic para pegar, la chincheta lo fija, × o Supr lo quita |
| Espacio, con un archivo elegido en el Explorador o el escritorio | Vista rápida de fotos, PDF, textos y vídeos (de los vídeos, solo una imagen fija). Las flechas pasan a otro archivo, la rueda pasa páginas, Espacio o Esc la cierran |
| Menú Ver > Guardar las ventanas como grupo | Crea un icono que abre esas aplicaciones y las coloca donde estaban. Clic derecho en él para cambiarlo |
| Widgets del escritorio | Reloj, calendario, tiempo, equipo, pendientes y música. Se mueven arrastrándolos y se alinean con el de al lado al soltarlos; clic derecho para quitarlos. Clic en el tiempo para elegir ciudad, en el calendario para abrirlo y en + para apuntar algo |
| Alt + Tab | Ventanas abiertas en vivo; flechas para moverte, soltar Alt para elegir, Esc para cancelar |
| Alt + Espacio, o la lupa de la barra superior | Busca aplicaciones, ventanas, archivos, cuentas (`12*(3+4)`) y la web; Ctrl + Intro o clic derecho enseña la carpeta del archivo |
| Píldora de música | Aparece cuando algo suena; clic para carátula, pausa, siguiente y avance. Con **Letra de las canciones** encendida en Ajustes, también la letra a su ritmo; clic en un renglón salta a él |
| Centro de control > Portal | Pasa fotos, archivos y textos entre el móvil y el equipo: se escanea un código QR y se abre una página, sin instalar nada. Mientras algo cruza, la foto se deshace en granos de luz de un lado y se arma en el otro, con el avance real, y al final dice que ya está al otro lado. Solo funciona en la misma red y mientras el Portal está abierto. También se puede empezar desde el Explorador: clic derecho en uno o varios archivos > Mostrar más opciones > Enviar por el Portal (se quita en Ajustes > General) |
| Ajustes > Ventanas y pantalla > Esquinas activas | Parar el ratón arriba a la izquierda enseña todas las ventanas; arriba a la derecha, el centro de control. Viene apagado |
| Centro de control > Reloj | Temporizador y cronómetro. Mientras corren se ven en el centro de la barra; al acabar suena una alarma y sale un aviso para detenerla o repetir en 5 minutos |
| Centro de control > Sonido | Volumen de cada aplicación, por dónde suena el equipo y qué micrófono usa, cada uno con su nombre |
| Ajustes > Ventanas y pantalla > Redondeo de las ventanas | De como las deja Windows a 32 puntos, también las maximizadas |
| Ajustes > Aspecto > Herramientas de Windows en el panel | Vienen escondidas: solo salen al buscarlas por su nombre |
| Avisos cortos en la barra | Dicen que se ha copiado algo o que se han conectado unos auriculares, con su batería. Clic para abrir lo suyo |
| Calendario > + | Apunta una cita para ese día: «18:30 dentista». Avisa 10 minutos antes; × la quita |
| Papelera del dock | Clic para abrirla, clic derecho para vaciarla, que pide confirmarlo. Suelta archivos encima para tirarlos |
| Clic derecho en una aplicación del dock | Sus documentos recientes, si los comparte con Windows |
| Centro de control > clic en el nombre de Wi-Fi | Redes al alcance: conectar, cambiar de una a otra o escribir la contraseña |
| Clic en la esquina de abajo a la derecha | Enseña el escritorio; otro clic lo devuelve todo |
| Ajustes > Sonidos | Nueve paquetes para las notificaciones y para conectar y desconectar un USB, todo a la vez. Con «Windows», o al desinstalar, vuelven los que tenías |
| Ajustes > Vidrio | Tipo de vidrio, transparencia, color, desenfoque, refracción y el grosor, brillo y arcoíris del borde. Un botón lo deja como venía |
| Abrir una aplicación | Su icono rebota en el dock hasta que aparece la ventana, se abra desde donde se abra |
| Ajustes > Dock | Además del tamaño: dock en todas las pantallas y vidrio de lado a lado |
| Ajustes > General | Idioma (español o inglés) y volver a ver la bienvenida |
| Clic en red, volumen o batería | Centro de control: Wi-Fi, Bluetooth, sonido y brillo |
| Clic en un icono | Abre la aplicación, la trae al frente o la minimiza |
| Ajustes > Aspecto > Tema | Oscuro, claro o automático. El dock y Windows cambian siempre a la vez, lo cambies desde donde lo cambies |
| Botones de un aviso | Se pulsan en el propio aviso de vidrio; «Responder» saca el de Windows, que es donde se escribe |
| Arrastrar una ventana flotante | Aplicaciones y Ajustes se mueven cogiéndolas por una parte libre |
| Abrir una aplicación | La ventana sale de su icono y crece hasta su sitio. Se quita en Ajustes > Ventanas |
| Minimizar una ventana | Se encoge hasta su icono del dock, y sale de él al volver desde Vitral Dock |
| Dejar el ratón encima | Muestra sus ventanas en vivo; clic para ir a una, × para cerrarla |
| Clic con la rueda | Abre otra ventana |
| Girar la rueda sobre el dock | Sube o baja el volumen |
| Clic derecho | Solo lo de esa aplicación: sus ventanas, abrir otra, nueva pestaña en los navegadores, quitarla del dock y cerrarla. Los ajustes de Vitral Dock y cerrarlo están en el logo de la barra de arriba |
| Clic derecho en Inicio | Menú avanzado de Windows |
| Clic derecho en una aplicación del menú | Dejarla en el dock o ver en qué carpeta está |
| Arrastrar un icono | Cambia el orden |
| Arrastrar una aplicación desde la ventana de aplicaciones | La deja en el dock, en el sitio donde la sueltes |
| Dejar un icono quieto encima de otro y soltar | Crea una carpeta. Clic para abrirla, clic en su nombre para cambiarlo; arrastra una aplicación de dentro al dock para sacarla |
| Arrastrarlo muy arriba o hasta la papelera, o clic derecho | Lo quita del dock. El programa no se borra |
| Soltar un `.exe` o acceso directo encima | Lo añade |
| Soltar cualquier otro archivo o carpeta encima | Lo guarda en la cesta azul del dock. Ábrela y arrástralo a otra carpeta o a un correo; «Llevar todos» los lleva juntos. Los archivos no se mueven hasta que los sueltas |
| Número rojo en un icono | Avisos que llegaron desde la última vez que usaste esa aplicación. Una barra pequeña es el progreso de una descarga o copia |
| Flecha `^` | Bandeja de vidrio con los iconos de tus programas. Clic, doble clic y clic derecho llegan a cada programa |

</details>

<details>
<summary><b>Tus datos y los archivos que guarda</b></summary>

Los ajustes se guardan en `ajustes.ini`, los accesos directos en `anclados` y cuántas veces abres cada aplicación
desde el menú en `uso.ini`, y lo que ordenas en ese panel en `panel.ini`. Las notificaciones solo se muestran: no se guardan. Lo que copias
está solo en memoria y se pierde al cerrar; lo que fijas se guarda cifrado para tu usuario en `portapapeles.dat`. No se apunta lo que
los gestores de contraseñas marcan como privado. Nada sale del equipo, salvo la búsqueda de versiones nuevas, que pregunta a GitHub una vez al día sin mandar datos tuyos y se apaga en Ajustes > General, y tres cosas que eliges tú: «Buscar en la web», que abre esa
búsqueda en Google con tu navegador; la ciudad del tiempo, que se consulta en open-meteo.com cada media hora; y, si la enciendes, la letra de las canciones, que manda el título, el artista y la duración a lrclib.net. La letra no se guarda. La contraseña de una red Wi-Fi solo se le da a Windows. Si algo falla, queda apuntado en `error.txt`. Si el dock se cae, se bloquea o se reinicia la tarjeta gráfica, se abre solo otra vez (hasta tres veces en diez minutos; después deja la barra de Windows). Los ajustes se guardan con una copia anterior por si se va la luz. La primera vez se copian
los de la barra de tareas; los originales no se tocan. Al iniciar con Windows usa una tarea programada tuya llamada `VitralDock`, que se
abre sin esperar a la lista de programas de inicio. Para empezar de cero, cierra el dock y borra esos archivos.

</details>

<details>
<summary><b>Cómo funciona el Portal</b></summary>

Escucha solo mientras está abierto y se cierra tras 10 minutos sin uso. La dirección lleva una clave que cambia cada vez. Lo que llega se guarda en `Descargas\Portal` sin pisar nada. Para enseñar qué viaja, el teléfono manda antes una vista pequeña de cada foto; solo está en memoria. «Ya está en tu teléfono» quiere decir que la página la tiene: para guardarla en Fotos hay que mantenerla pulsada. La primera vez, Windows pregunta si deja pasar a Vitral Dock por la red: hay que aceptarlo para el tipo de red en uso. Los archivos viajan sin cifrar dentro de la red local, así que no conviene usarlo en una red pública o ajena.

</details>

<details>
<summary><b>Límites conocidos</b></summary>

- Las aplicaciones que traen su propio sonido siguen usando el suyo.
- A pantalla completa, y con un programa de administrador delante, la tecla Windows, Windows + Tab, Alt + Tab, Alt + Espacio, Recortar y Proyectar son los de Windows.
- Windows no deja leer los menús propios de cada programa: Archivo, Edición y Ver le mandan el atajo de siempre (Ctrl + S, Ctrl + C…). Si el programa no usa ese atajo, no pasa nada.
- El dock sale en la pantalla principal; **Dock en todas las pantallas**, en Ajustes, pone otro en cada una y oculta también su barra de tareas. En los demás se abren y cambian aplicaciones, pero ordenarlas, soltar archivos y las vistas en vivo son del principal.
- Una actualización solo se instala si viene de este proyecto y coinciden su huella SHA-256 y su número de versión. No hay firma digital: la confianza está en la cuenta de GitHub que la publica. Si abriste el dock sin instalarlo, te lleva a la página de descarga.
- Para ver las redes Wi-Fi, Windows puede pedir el permiso de ubicación. Las de empresa, con usuario y contraseña, se conectan desde Configuración.
- La letra sale solo si la canción está en lrclib.net y el reproductor le dice a Windows el artista.
- En inglés, los nombres de programas y los mensajes de Windows siguen en el idioma de tu Windows, y el instalador, en español.
- En una carpeta caben 24 aplicaciones. Las que estén abiertas salen además sueltas a la derecha del dock.
- La vista de todas las ventanas sale en la pantalla principal, con las de todas las pantallas. Solo enseña las del escritorio virtual en uso y no los gestiona: para eso, apaga **Todas las ventanas** en Ajustes y Windows + Tab vuelve a ser el de Windows.
- Para dibujar la animación al minimizar se apaga la de Windows en cada ventana mientras el dock está abierto, y con ella las de maximizar y cerrar; vuelven al salir de él y no se guarda en sus ajustes. Si la tenías quitada en Windows, tampoco sale esta. Una ventana recuperada desde fuera del dock aparece sin animación.
- Al abrir, la ventana sale de su icono y crece. Los programas que contestan tarde, los que se abren como administrador y los diálogos usan la entrada suave de Windows.
- «Redondear todas las ventanas» redondea también las que Windows deja cuadradas. El radio lo fija Windows y es el mismo para todas: no deja ponerlo más grande.
- Los botones de un aviso duran lo que Windows mantiene el suyo, unos 5 segundos. Se leen de su ventanita con las funciones de accesibilidad.
- Las citas son propias: no se leen las de Outlook ni Google. Se guardan en `citas.txt`, junto a los ajustes, sin cifrar, y solo avisan con el dock abierto.
- El redondeo de las ventanas no las toca: pone encima de cada esquina una lámina que enseña lo que hay detrás. Mientras arrastras una ventana, las láminas van con ella; si la mueve otro programa, se quitan y vuelven al parar. No se aplica a pantalla completa. Los documentos recientes, solo en los programas que los comparten: son pocos.
- En reposo devuelve a Windows la memoria que no usa. El Administrador de tareas enseña entonces mucha menos, aunque la reservada en total casi no cambia.
- El modo avión apaga Wi-Fi y Bluetooth, pero no enciende el modo avión de Windows. No molestar oculta los avisos salvo las llamadas y las alarmas; su sonido lo pone Windows y sigue sonando.
- La luz nocturna es propia y no cambia la de Windows: no conviene tener las dos a la vez. Se quita al cerrar el dock, igual que mantener despierto.
- Las categorías se deducen de la carpeta y el nombre de cada programa: lo que no se reconoce queda en Otras. Puedes cambiarlas con el clic derecho. Las herramientas de Windows, los manuales y enlaces solo salen al buscar.
- El acople de ventanas de Windows se apaga mientras el dock está abierto y vuelve al cerrarlo; no se guarda en sus ajustes. Las ventanas de programas
  abiertos como administrador no se pueden colocar.
- El progreso solo sale en programas que lo muestran en la barra de tareas. Los que ya estaban abiertos cuando arrancó el dock pueden seguir enviándolo a la barra de Windows hasta que se vuelvan a abrir.
- El historial del portapapeles guarda 60 cosas, además de las fijadas. Vista rápida no funciona con archivos que solo están en la nube.
- Un grupo guarda qué aplicaciones y dónde, no los documentos que tenían abiertos.
- Los widgets quedan debajo de las ventanas y no trabajan mientras están tapados. No esquivan los iconos del escritorio. Tus pendientes se guardan en `pendientes.txt`, junto a los ajustes, sin cifrar.
- Mientras el dock está abierto oculta los avisos emergentes de Windows (se puede apagar en Ajustes); **Ver original** recupera el suyo, y
  las llamadas, alarmas y recordatorios también salen de vidrio y se quedan hasta que respondes. Una aplicación que dibuja su propia ventana de llamada la sigue enseñando. No se cambia ningún ajuste de Windows y se respeta No molestar.
- La búsqueda de archivos usa el índice de Windows: no encuentra lo que esté en carpetas sin indexar.
- Los menús que salen con clic derecho en la bandeja los dibuja cada programa, así que conservan su propio aspecto. Los iconos de programas abiertos como administrador pueden no responder.
- No sale al compartir la pantalla ni en las capturas de otros programas. Es necesario para que el vidrio no se vea a sí mismo. En las de su propio recorte sí salen el dock y la barra superior.

</details>

<details>
<summary><b>Para programadores: compilarlo y cambiarlo</b></summary>

`construir.ps1` crea `VitralDock.exe` con el compilador incluido en Windows. Cierra antes el dock.
`instalador.ps1` lo construye y además crea `VitralDock-Instalar.exe`, a partir de `src/Instalador.cs`.
El nombre visible está en una sola línea: `Programa.Nombre`, en `src/Dock.cs`.

- `src/vidrio.hlsl`: aspecto del vidrio.
- `src/Dock.cs`: animaciones, ratón, menú y estilos.
- `src/Panel.cs`: vistas previas.
- `src/Hoja.cs`: panel de vidrio que comparten el menú, el centro de control y el clic derecho.
- `src/MenuApps.cs`, `src/Centro.cs`, `src/MenuVidrio.cs`: lo que se ve en ese panel.
- `src/Superior.cs`: barra superior. `src/Menus.cs`: sus menús. `src/Musica.cs`: píldora y panel de música.
- `src/Avisos.cs`: calendario y notificaciones. `src/Emergentes.cs`: avisos emergentes. `src/Indicador.cs`: volumen y brillo. `src/Ventanas.cs`: ventanas a los lados. `src/Bandeja.cs`: iconos de la bandeja. `src/Recorte.cs`: recortar la pantalla. `src/Proyectar.cs`: segunda pantalla. `src/Mas.cs`: ajustes rápidos y luz nocturna. `src/Carpetas.cs`: carpetas y arrastrar hasta el dock. `src/Abre.cs`: animación al abrir y esquinas redondas. `src/Genio.cs` y `src/Malla.cs`: animación al minimizar, en su propio hilo y dibujada de una pasada por la tarjeta gráfica. `src/Fluidez.cs`: mide las animaciones. `src/Tema.cs`: tema oscuro, claro o automático. `src/Botones.cs`: botones de los avisos y mensajes propios. `src/Portapapeles.cs`: historial. `src/Grupos.cs`: grupos de ventanas. `src/Vistazo.cs`: vista rápida. `src/Estante.cs`: cesta de archivos. `src/Insignias.cs`: números y progreso. `src/Widgets.cs` y `src/Piezas.cs`: widgets. `src/Llamadas.cs`: prueba de llamadas y alarmas. `src/Vidrio.cs`: los tipos de vidrio y sus ajustes. `src/Estable.cs`: comprueba que nada cambia de tamaño sin motivo. `src/Parpadeo.cs`: comprueba que nada parpadea. `src/Apertura.cs`: comprueba que todas las aplicaciones se abren igual. `src/Inicio.cs`: abrirse con Windows. `src/Panorama.cs`: todas las ventanas a la vez. `src/Cambio.cs`: Alt + Tab. `src/Busca.cs`: búsqueda rápida.
- `src/Vivo.cs`: temporizador, cronómetro, avisos cortos y batería de auriculares. `src/Mezclador.cs`: volumen por aplicación. `src/Citas.cs`: citas. `src/Papelera.cs`: papelera y documentos recientes. `src/Memoria.cs`: memoria en reposo.
- `src/Firme.cs`: guardar sin perder nada, apuntar los fallos y volver a abrirse. `src/Esquinas.cs`: redondeo de las ventanas. `src/Redes.cs`: redes Wi-Fi. `src/Letrista.cs`: letra de las canciones. `src/Rincon.cs`: esquina de escritorio. `src/Pase.cs`: devuelve a Windows el cambio de fondos que pausaban las versiones anteriores a la 0.26.6. `src/Timbres.cs`: paquetes de sonidos, fabricados por el propio programa. `src/Portal.cs`: el Portal y su página. `src/Enviar.cs`: «Enviar por el Portal» en el clic derecho de Windows. `src/Granos.cs`: lo que se ve mientras algo cruza. `src/Oyente.cs`: escucha de la música en un proceso aparte. `src/Gemelo.cs`: dock en las demás pantallas. `src/Bienvenida.cs`: primera vez. `src/Idioma.cs` e `src/ingles.txt`: idiomas; para corregir una traducción basta con ese texto.
- `src/Actualiza.cs`: versiones nuevas. El proyecto de GitHub está en una sola línea: `Actualiza.Proyecto`.
- `src/Preferencias.cs`: panel de ajustes. `src/Varios.cs`: une estas piezas con el dock y contiene sus pruebas.
- `src/Placa.cs`: da la misma forma a todos los iconos.
- `src/TeclaWin.cs`: tecla Windows, Windows + Tab, Alt + Tab, Alt + Espacio, volumen, recorte, proyectar, Espacio en el Explorador y Windows + A, N, S, Q y V. Solo reconoce esas combinaciones; no guarda ni envía lo que escribes.
- `src/Barra.cs`: sustitución de la barra de tareas, volumen, red y batería.
- `src/Apps.cs`: aplicaciones, iconos y ajustes.
- `src/Grafico.cs`: captura de pantalla y tarjeta gráfica.
- `icono.ps1`: dibuja el icono.

Pruebas: `VitralDock.exe --prueba carpeta` (imágenes y consumo), `--funciones carpeta`, `--barra carpeta`, `--paneles carpeta`, `--apps carpeta`, `--arriba carpeta`, `--menus carpeta`, `--fluidez carpeta` (cuadros por segundo de cada animación), `--minimizar carpeta` (el efecto de minimizar, cuadro a cuadro), `--abrir carpeta` (ventanas que crecen desde su icono y menú del dock), `--origen carpeta` (de dónde sale el panel de aplicaciones),
`--avisos carpeta` (necesita un aviso titulado «Prueba Vitral»), `--teclas carpeta`, `--ajustes carpeta`, `--emergentes carpeta`, `--asomo carpeta`, `--indicador carpeta`, `--ventanas carpeta` (mueve el ratón), `--recorte carpeta`, `--proyectar carpeta` (no cambia las pantallas), `--carpetas carpeta`, `--carpetas2 carpeta`, `--panorama carpeta`, `--genio carpeta`, `--tema carpeta`, `--recorrido carpeta` (da vueltas por toda la interfaz; los minutos van en la variable `VITRAL_MINUTOS`, 60 si no se dice), `--fugas carpeta` (repite cada acción y mira si deja memoria ocupada), `--botones carpeta`, `--portapapeles carpeta`, `--copiado carpeta` (en un espacio aislado: no toca tu portapapeles), `--grupos carpeta`, `--vistazo carpeta`, `--estante carpeta`, `--insignias carpeta`, `--widgets carpeta` (pide el tiempo de Madrid), `--llamadas carpeta`, `--estable carpeta` y `--estable2 carpeta` (miden cada botón e icono en todos los cuadros), `--mas carpeta` (tiñe la pantalla unos segundos; no apaga las radios), `--bandeja carpeta` (con `--icono archivo` abierto antes), `--vivo carpeta`, `--mezclador carpeta` (no cambia tu sonido), `--citas carpeta`, `--parpadeo carpeta` (mide el brillo en todos los cuadros), `--apertura carpeta` (abre el Mapa de caracteres), `--papelera carpeta` (no toca la tuya), `--memoria carpeta`, `--redes carpeta` (no se conecta a nada), `--ancho carpeta`, `--letra carpeta` (consulta una canción), `--redondeo carpeta`, `--quitar carpeta`, `--entradas carpeta`, `--asiento carpeta` (abre el panel de aplicaciones y busca saltos entre cuadros), `--encima carpeta` (pasa por el centro de control sin mover tu ratón), `--ocultar carpeta` (oculta y saca el dock muchas veces y mide las paradas), `--tirones carpeta` (dice qué función detiene el dibujo al tocar los ajustes), `--pase carpeta`, `--sonidos carpeta` (en una rama de prueba del registro: no cambia los tuyos), `--portal carpeta`, `--menuwindows carpeta`, `--buscador carpeta`, `--rafagas carpeta` (envía avisos propios y borra solo esos) y `--granos carpeta` (envíos dentro del equipo; no abre nada a la red), `--gemelo carpeta`, `--bienvenida carpeta`, `--ingles carpeta`, `--actualiza carpeta` (con un GitHub fingido dentro del equipo) y `--gasto carpeta`.
Usan los ajustes de la carpeta del programa, así que conviene ejecutarlas sobre una copia.

</details>

## English

Vitral Dock is a free, open-source glass dock for Windows 11. It replaces the taskbar while it is open and gives it back when you close it. It includes an app launcher, a menu bar, a control centre, widgets, a view of all your windows and a way to send files between your phone and your PC.

Download `VitralDock-Instalar.exe` from the [latest release](https://github.com/solucionesentunegociogroup/vitral-dock/releases/latest). The installer is in Spanish; the dock itself can be switched to English in **Ajustes > General**. It is not digitally signed, so Windows may warn about an unknown publisher.

---

<p align="center">
  <img src="imagenes/logo.png" alt="Logo de Vitral Dock" width="72"><br>
  <b>Vitral Dock</b><br>
  <sub>Hecho por Soluciones en tu Negocio · Licencia <a href="LICENSE">MIT</a></sub>
</p>
