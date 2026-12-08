const baseUrl = process.env.DEMO_API_URL ?? 'http://localhost:5080'
const adminUser = process.env.DEMO_ADMIN_USER
const adminPassword = process.env.DEMO_ADMIN_PASSWORD
const demoPassword = process.env.DEMO_PASSWORD
if (!adminUser || !adminPassword || !demoPassword || demoPassword.length < 12) {
  console.error('Defina DEMO_ADMIN_USER, DEMO_ADMIN_PASSWORD y DEMO_PASSWORD (12 caracteres o más).')
  process.exit(1)
}

let seed = 20261208
const random = () => ((seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648)
const pick = (items) => items[Math.floor(random() * items.length)]
const between = (min, max) => min + Math.floor(random() * (max - min + 1))
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))

async function call(token, branchId, method, path, body) {
  for (;;) {
    const headers = { Accept: 'application/json' }
    if (token) headers.Authorization = `Bearer ${token}`
    if (branchId) headers['X-Branch-Id'] = String(branchId)
    if (body !== undefined) headers['Content-Type'] = 'application/json'
    const response = await fetch(`${baseUrl}${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
    if (response.status === 429) {
      console.log('Límite de inicios de sesión alcanzado; espero un minuto.')
      await sleep(61_000)
      continue
    }
    const data = response.status === 204 ? null : await response.json().catch(() => null)
    if (!response.ok) throw new Error(`${method} ${path}: ${String(response.status)} ${data?.title ?? ''}`)
    return data
  }
}

const sessions = new Map()
async function login(userName, password = demoPassword) {
  if (!sessions.has(userName)) {
    const result = await call(null, null, 'POST', '/api/auth/login', { identifier: userName, password })
    sessions.set(userName, result.accessToken)
  }
  return sessions.get(userName)
}

const as = (token, branchId) => ({
  get: (path) => call(token, branchId, 'GET', path),
  post: (path, body) => call(token, branchId, 'POST', path, body),
  put: (path, body) => call(token, branchId, 'PUT', path, body),
})

const admin = as(await login(adminUser, adminPassword))
const companies = await admin.get('/api/companies')
if (companies.some((company) => company.name === 'Transportes Cordillera')) {
  console.log('Los datos de demostración ya están cargados. No se agregó nada.')
  process.exit(0)
}

const initial = companies[0]
const norte = await admin.post(`/api/companies/${String(initial.id)}/branches`, { name: 'Taller Norte', address: 'Av. Circunvalación 4100', isEnabled: true })
const cordillera = await admin.post('/api/companies', { name: 'Transportes Cordillera', isEnabled: true })
const mendoza = await admin.post(`/api/companies/${String(cordillera.id)}/branches`, { name: 'Base Mendoza', address: 'Acceso Este km 8', isEnabled: true })
const sanJuan = await admin.post(`/api/companies/${String(cordillera.id)}/branches`, { name: 'Base San Juan', address: 'Ruta 40 y calle 11', isEnabled: true })
const branches = [initial.branches[0], norte, mendoza, sanJuan]
console.log(`Locales: ${branches.map((branch) => branch.name).join(', ')}`)

const people = [
  { userName: 'gerente.demo', displayName: 'Laura Giménez', roles: ['Manager'], branches: branches.map((branch) => branch.id) },
  { userName: 'panol.centro', displayName: 'Héctor Ruiz', roles: ['StoreKeeper'], branches: [branches[0].id, norte.id] },
  { userName: 'panol.cordillera', displayName: 'Marta Sosa', roles: ['StoreKeeper'], branches: [mendoza.id, sanJuan.id] },
  { userName: 'jefe.centro', displayName: 'Diego Ferreyra', roles: ['WorkshopChief'], branches: [branches[0].id, norte.id] },
  { userName: 'jefe.cordillera', displayName: 'Paula Quiroga', roles: ['WorkshopChief'], branches: [mendoza.id, sanJuan.id] },
  { userName: 'mecanico.centro', displayName: 'Javier Molina', roles: ['Mechanic'], branches: [branches[0].id, norte.id] },
  { userName: 'mecanico.norte', displayName: 'Sergio Paz', roles: ['Mechanic'], branches: [norte.id] },
  { userName: 'mecanico.cordillera', displayName: 'Nicolás Vera', roles: ['Mechanic'], branches: [mendoza.id, sanJuan.id] },
  { userName: 'consulta.demo', displayName: 'Ana Benítez', roles: ['User'], branches: [branches[0].id] },
]
for (const person of people) {
  await admin.post('/api/users', { displayName: person.displayName, userName: person.userName, email: `${person.userName}@taller.test`, password: demoPassword, roles: person.roles, branchIds: person.branches })
}
console.log(`Cuentas: ${people.map((person) => person.userName).join(', ')}`)

const manager = as(await login('gerente.demo'))
const clientNames = [
  ['Logística del Plata S.A.', '30-71234567-1', 'Compras, 351 555-0101'],
  ['Frigorífico Los Álamos', '30-70987654-2', 'Mantenimiento, 351 555-0102'],
  ['Transporte Escolar Arcoíris', '20-28765432-3', 'Silvia, 351 555-0103'],
  ['Municipalidad de Villa Nueva', '30-99912345-4', 'Parque automotor'],
  ['Expreso Andino', '30-71555666-5', 'Flota, 261 555-0105'],
  ['Distribuidora Cuyo', '30-71888999-6', 'Logística, 264 555-0106'],
  ['Agro Servicios del Sur', '30-71444333-7', 'Taller, 261 555-0107'],
  ['Mudanzas Express', '20-30111222-8', 'Rubén, 351 555-0108'],
]
const clients = []
for (const [name, taxId, contact] of clientNames) clients.push(await manager.post('/api/clients', { name, taxId, contact, isEnabled: true }))

const existingCategories = (await admin.get('/api/categories?pageSize=100')).items
const catalog = {
  Filtros: [['FIL', 'Filtro de aceite', 'unidad'], ['FIL', 'Filtro de aire primario', 'unidad'], ['FIL', 'Filtro de combustible', 'unidad'], ['FIL', 'Filtro separador de agua', 'unidad'], ['FIL', 'Filtro de habitáculo', 'unidad']],
  Frenos: [['FRE', 'Pastillas de freno delanteras', 'juego'], ['FRE', 'Cinta de freno trasera', 'juego'], ['FRE', 'Disco de freno ventilado', 'unidad'], ['FRE', 'Pulmón de freno doble', 'unidad'], ['FRE', 'Válvula relé de freno', 'unidad']],
  Lubricantes: [['LUB', 'Aceite de motor 15W40', 'litro'], ['LUB', 'Aceite de caja 80W90', 'litro'], ['LUB', 'Grasa de litio', 'kg'], ['LUB', 'Líquido de frenos DOT 4', 'litro'], ['LUB', 'Refrigerante concentrado', 'litro']],
  Neumáticos: [['NEU', 'Cubierta 295/80 R22.5 tracción', 'unidad'], ['NEU', 'Cubierta 275/80 R22.5 direccional', 'unidad'], ['NEU', 'Cámara 900-20', 'unidad'], ['NEU', 'Válvula de neumático', 'unidad']],
  Electricidad: [['ELE', 'Batería 12 V 180 Ah', 'unidad'], ['ELE', 'Alternador 24 V', 'unidad'], ['ELE', 'Motor de arranque 24 V', 'unidad'], ['ELE', 'Fusible 30 A', 'unidad'], ['ELE', 'Relé 24 V', 'unidad']],
  Iluminación: [['ILU', 'Lámpara H7 24 V', 'unidad'], ['ILU', 'Faro trasero LED', 'unidad'], ['ILU', 'Baliza giratoria', 'unidad']],
  Suspensión: [['SUS', 'Amortiguador delantero', 'unidad'], ['SUS', 'Pulmón de suspensión neumática', 'unidad'], ['SUS', 'Buje de elástico', 'unidad'], ['SUS', 'Barra estabilizadora', 'unidad']],
  Transmisión: [['TRA', 'Kit de embrague', 'juego'], ['TRA', 'Cruceta de cardán', 'unidad'], ['TRA', 'Retén de diferencial', 'unidad']],
  Motor: [['MOT', 'Correa poly-V', 'unidad'], ['MOT', 'Tensor de correa', 'unidad'], ['MOT', 'Junta de tapa de cilindros', 'unidad'], ['MOT', 'Inyector diésel', 'unidad'], ['MOT', 'Turbo compresor', 'unidad']],
  Refrigeración: [['REF', 'Bomba de agua', 'unidad'], ['REF', 'Termostato', 'unidad'], ['REF', 'Manguera de radiador', 'unidad']],
  Seguridad: [['SEG', 'Matafuego 5 kg', 'unidad'], ['SEG', 'Balizas triangulares', 'juego'], ['SEG', 'Chaleco reflectivo', 'unidad']],
}
const categoryIds = {}
for (const name of Object.keys(catalog)) {
  const found = existingCategories.find((category) => category.name.toLowerCase() === name.toLowerCase())
  categoryIds[name] = found ? found.id : (await as(await login('panol.centro')).post('/api/categories', { name })).id
}

const keepers = { [branches[0].id]: 'panol.centro', [norte.id]: 'panol.centro', [mendoza.id]: 'panol.cordillera', [sanJuan.id]: 'panol.cordillera' }
const chiefs = { [branches[0].id]: 'jefe.centro', [norte.id]: 'jefe.centro', [mendoza.id]: 'jefe.cordillera', [sanJuan.id]: 'jefe.cordillera' }
const mechanics = { [branches[0].id]: ['mecanico.centro'], [norte.id]: ['mecanico.centro', 'mecanico.norte'], [mendoza.id]: ['mecanico.cordillera'], [sanJuan.id]: ['mecanico.cordillera'] }
const brands = [['Mercedes-Benz', ['Atego 1726', 'Actros 2041', 'OF 1721', 'Sprinter 515']], ['Scania', ['R450', 'P310', 'G410']], ['Iveco', ['Tector 170E28', 'Stralis 460', 'Daily 70C17']], ['Volkswagen', ['Constellation 17.280', 'Delivery 11.180']], ['Ford', ['Cargo 1723', 'Transit 350']]]
const jobs = ['Service de 20.000 km', 'Cambio de pastillas y rectificado de discos', 'Revisión de pérdida de aire en el circuito de frenos', 'Cambio de embrague', 'Ruido en la suspensión delantera', 'Cambio de batería y revisión de carga', 'Alineación y balanceo', 'Service de caja y diferencial', 'Falla de arranque en frío', 'Recalentamiento del motor', 'Reemplazo de luces traseras', 'Revisión técnica obligatoria', 'Cambio de cubiertas del eje trasero', 'Pérdida de aceite en el cárter', 'Cambio de correa y tensor']
const letters = 'ABCDEFGHJKLMNPRSTUVWXYZ'
let usedPlates = new Set()
const plate = () => {
  for (;;) {
    const value = `${pick(letters)}${pick(letters)}${String(between(100, 999))}${pick(letters)}${pick(letters)}`
    if (!usedPlates.has(value)) { usedPlates.add(value); return value }
  }
}

const totals = { parts: 0, vehicles: 0, orders: 0, movements: 0 }
for (const [index, branch] of branches.entries()) {
  const keeper = as(await login(keepers[branch.id]), branch.id)
  const chief = as(await login(chiefs[branch.id]), branch.id)
  const parts = []
  let number = 100 + index * 100
  for (const [category, items] of Object.entries(catalog)) {
    for (const [prefix, name, unit] of items) {
      if (random() < 0.15) continue
      number += 1
      const minimumStock = unit === 'litro' ? between(20, 60) : between(2, 10)
      parts.push(await keeper.post('/api/parts', { code: `${prefix}-${String(number).padStart(4, '0')}`, name, description: `${name} para flota pesada.`, categoryId: categoryIds[category], unit, location: `Estante ${pick(['A', 'B', 'C', 'D'])}-${String(between(1, 12))}`, minimumStock, isEnabled: true }))
    }
  }
  const stock = new Map()
  for (const part of parts) {
    const purchases = random() < 0.12 ? 0 : between(1, 3)
    let quantity = 0
    for (let i = 0; i < purchases; i++) {
      const amount = part.minimumStock * between(1, 3) + between(0, 6)
      await keeper.post(`/api/parts/${String(part.id)}/movements`, { type: 'Entry', quantity: amount, reason: pick(['Compra a proveedor', 'Reposición mensual', 'Compra urgente']) })
      quantity += amount
      totals.movements++
    }
    if (quantity > 5 && random() < 0.2) {
      const delta = -between(1, 3)
      await keeper.post(`/api/parts/${String(part.id)}/movements`, { type: 'Adjustment', quantity: delta, reason: 'Diferencia en conteo de inventario' })
      quantity += delta
      totals.movements++
    }
    stock.set(part.id, quantity)
  }

  const vehicles = []
  for (let i = 0; i < between(14, 18); i++) {
    const [brand, models] = pick(brands)
    const client = random() < 0.3 ? pick(clients) : null
    vehicles.push(await chief.post('/api/vehicles', { plate: plate(), internalNumber: client ? `EXT-${String(between(1, 99))}` : `INT-${String(index + 1)}${String(i + 1).padStart(2, '0')}`, brand, model: pick(models), isEnabled: true, clientId: client?.id ?? null }))
  }
  if (random() < 0.7) {
    const retired = vehicles[vehicles.length - 1]
    await chief.put(`/api/vehicles/${String(retired.id)}`, { plate: retired.plate, internalNumber: retired.internalNumber, brand: retired.brand, model: retired.model, isEnabled: false, clientId: retired.clientId })
  }

  for (let i = 0; i < between(22, 30); i++) {
    const order = await chief.post('/api/work-orders', { vehicleId: pick(vehicles.slice(0, -1)).id, description: pick(jobs) })
    totals.orders++
    if (random() < 0.2) continue
    const mechanicName = pick(mechanics[branch.id])
    const mechanic = as(await login(mechanicName), branch.id)
    await mechanic.put(`/api/work-orders/${String(order.id)}/status`, { status: 'InProgress' })
    const exits = []
    for (let j = 0; j < between(1, 4); j++) {
      const part = pick(parts)
      const available = stock.get(part.id) ?? 0
      if (available < 1) continue
      const quantity = Math.min(available, part.unit === 'litro' ? between(4, 20) : between(1, 3))
      exits.push(await mechanic.post(`/api/parts/${String(part.id)}/movements`, { type: 'Exit', quantity, reason: 'Uso en la orden', workOrderId: order.id }))
      stock.set(part.id, available - quantity)
      totals.movements++
    }
    if (exits.length > 0 && random() < 0.15) {
      const returned = pick(exits)
      await keeper.post(`/api/movements/${String(returned.id)}/reversal`, { reason: 'Devolución al pañol: no se utilizó' })
      stock.set(returned.partId, (stock.get(returned.partId) ?? 0) - returned.quantity)
      totals.movements++
    }
    if (random() < 0.55) await chief.put(`/api/work-orders/${String(order.id)}/status`, { status: 'Closed' })
  }
  totals.parts += parts.length
  totals.vehicles += vehicles.length
  console.log(`${branch.name}: ${String(parts.length)} repuestos y ${String(vehicles.length)} vehículos.`)
}

console.log(`Listo: ${String(clients.length)} clientes, ${String(people.length)} cuentas, ${String(totals.parts)} repuestos, ${String(totals.vehicles)} vehículos, ${String(totals.orders)} órdenes y ${String(totals.movements)} movimientos.`)
