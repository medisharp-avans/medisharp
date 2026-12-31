import type { RouteRecordRaw } from 'vue-router'

// Feature-namen als tekst: dit bestand wordt ook door e2e/routes.ts in Node geladen, zonder '@/'-alias.
// De RouteMeta-type controleert ze tegen `Feature` in '@/features'.

const routes: RouteRecordRaw[] = [
  // Auth routes
  {
    path: '/login',
    name: 'Login',
    component: () => import('@/views/auth/LoginView.vue'),
    meta: { feature: 'login', hideLayout: true },
  },
  {
    path: '/wachtwoord-vergeten',
    name: 'ForgotPassword',
    component: () => import('@/views/auth/ForgotPasswordView.vue'),
    meta: { feature: 'passwordReset', hideLayout: true },
  },
  {
    path: '/wachtwoord-herstellen',
    name: 'ResetPassword',
    component: () => import('@/views/auth/ResetPasswordView.vue'),
    meta: { feature: 'passwordReset', hideLayout: true },
  },
  {
    path: '/account-geblokkeerd',
    name: 'AccountLocked',
    component: () => import('@/views/auth/AccountLockedView.vue'),
    meta: { hideLayout: true },
  },
  {
    path: '/profiel',
    name: 'Profile',
    component: () => import('@/views/profile/ProfileView.vue'),
    meta: { feature: 'profile', title: 'Profiel', requiresAuth: true },
  },

  // Main routes
  {
    path: '/',
    name: 'Home',
    component: () => import('@/views/HomeView.vue'),
    meta: { title: 'Home', requiresAuth: true },
  },
  {
    path: '/afspraken',
    name: 'Appointments',
    component: () => import('@/views/appointments/AppointmentsStartView.vue'),
    // Een huisarts ziet de afspraak zelf niet (interview 2, 38:16–38:34).
    meta: {
      feature: 'appointments',
      title: 'Afspraken',
      requiresAuth: true,
      roles: ['Patient', 'Specialist', 'Ziekenhuismedewerker'],
    },
    children: [
      {
        path: 'open',
        name: 'OpenAppointments',
        component: () => import('@/views/appointments/AppointmentsView.vue'),
        meta: { roles: ['Specialist'] },
      },
      {
        // A child of /afspraken, so the menu item stays highlighted on this page.
        path: 'nieuw-specialist',
        name: 'NewAppointmentSpecialist',
        component: () => import('@/views/appointments/AppointmentsFormSpecialist.vue'),
        meta: {
          feature: 'appointmentPlanning',
          title: 'Nieuwe vervolgafspraak',
          roles: ['Specialist'],
        },
      },
    ],
  },
  {
    path: '/medisch-dossier',
    name: 'MedicalFile',
    component: () => import('@/views/medicalFiles/MedicalFileView.vue'),
    meta: {
      feature: 'medicalFile',
      requiresAuth: true,
      roles: ['Patient', 'Huisarts'],
    },
    children: [
      {
        path: 'onderzoeksresultaten',
        name: 'PatientMedicalResults',
        component: () => import('@/views/medicalFiles/medicalResults/MedicalResultsView.vue'),
        meta: {
          feature: 'medicalResults',
          roles: ['Patient', 'Huisarts'],
        },
      },
      {
        path: 'voorschrijvingen',
        name: 'Prescriptions',
        component: () => import('@/views/medicalFiles/prescriptions/PrescriptionsView.vue'),
        meta: {
          feature: 'prescriptions',
          title: 'Mijn voorschrijvingen',
          roles: ['Patient'],
        },
      },
    ],
  },
  {
    path: '/onderzoeksresultaten',
    name: 'ResearchResults',
    component: () => import('@/views/medicalFiles/ResearchResultStartView.vue'),
    meta: {
      feature: 'medicalResults',
      title: 'Onderzoeksresultaten',
      requiresAuth: true,
      roles: ['Specialist'],
    },
    children: [
      {
        path: 'nieuw',
        name: 'NewResearchResult',
        component: () => import('@/views/medicalFiles/medicalResults/NewResearchResultsView.vue'),
        meta: {
          feature: 'medicalResultsCreate',
          title: 'Nieuw onderzoeksresultaat',
          roles: ['Specialist'],
        },
      },
      {
        path: 'specialist',
        name: 'SpecialistResearchResults',
        component: () => import('@/views/medicalFiles/medicalResults/MedicalResultsView.vue'),
        meta: {
          feature: 'medicalResults',
          title: 'Aangemaakte onderzoeksresultaten',
          roles: ['Specialist'],
        },
      },
      {
        path: 'specialist/bewerken/:id',
        name: 'EditResearchResult',
        component: () => import('@/views/medicalFiles/medicalResults/EditResearchResultsView.vue'),
        meta: {
          feature: 'medicalResultsEdit',
          title: 'Onderzoeksresultaat bewerken',
          roles: ['Specialist'],
        },
      },
    ],
  },
  {
    path: '/verwijsbrieven',
    name: 'Referrals',
    component: () => import('@/views/referrals/ReferralsView.vue'),
    meta: {
      feature: 'referrals',
      title: 'Verwijsbrieven',
      requiresAuth: true,
      roles: ['Huisarts', 'Ziekenhuismedewerker'],
    },
    children: [
      {
        path: 'open',
        name: 'OpenReferrals',
        component: () => import('@/views/referrals/OpenReferralsView.vue'),
        meta: { roles: ['Huisarts', 'Ziekenhuismedewerker'] },
      },
      {
        path: 'nieuw',
        name: 'ReferralCreate',
        component: () => import('@/views/referrals/ReferralCreateView.vue'),
        meta: { roles: ['Huisarts'] },
      },
    ],
  },
  {
    path: '/patienten',
    name: 'Patients',
    component: () => import('@/views/patients/PatientsView.vue'),
    meta: {
      feature: 'patients',
      title: 'Patiënten',
      requiresAuth: true,
      roles: ['Huisarts', 'Ziekenhuismedewerker'],
    },
  },
  {
    path: '/declaraties',
    name: 'Claims',
    component: () => import('@/views/claims/ClaimsView.vue'),
    meta: {
      feature: 'claims',
      title: 'Declaraties',
      requiresAuth: true,
      roles: ['Administratiemedewerker'],
    },
  },
  {
    path: '/gebruikers',
    name: 'Users',
    component: () => import('@/views/admin/UsersView.vue'),
    meta: {
      feature: 'userManagement',
      title: 'Gebruikers',
      requiresAuth: true,
      roles: ['Systeembeheerder'],
    },
  },
  {
    path: '/gebruikers/nieuw',
    name: 'UserCreate',
    component: () => import('@/views/admin/UserFormView.vue'),
    meta: {
      feature: 'userManagement',
      title: 'Nieuwe gebruiker',
      requiresAuth: true,
      roles: ['Systeembeheerder'],
    },
  },
  {
    // Only the id in the URL, never a name or email address (DoD 18).
    path: '/gebruikers/:id(\\d+)',
    name: 'UserEdit',
    component: () => import('@/views/admin/UserFormView.vue'),
    meta: {
      feature: 'userManagement',
      title: 'Gebruiker wijzigen',
      requiresAuth: true,
      roles: ['Systeembeheerder'],
    },
  },
  {
    path: '/audit-trail',
    name: 'AuditTrail',
    component: () => import('@/views/admin/AuditTrailView.vue'),
    meta: { feature: 'auditTrail', requiresAuth: true, roles: ['Systeembeheerder'] },
  },

  // Error routes
  {
    path: '/400',
    name: '400',
    component: () => import('@/views/errors/400View.vue'),
    meta: { title: 'Ongeldig verzoek', hideLayout: true },
  },
  {
    path: '/401',
    name: '401',
    component: () => import('@/views/errors/401View.vue'),
    meta: { title: 'Niet ingelogd', hideLayout: true },
  },
  {
    path: '/403',
    name: '403',
    component: () => import('@/views/errors/403View.vue'),
    meta: { title: 'Geen toegang', hideLayout: true },
  },
  {
    path: '/404',
    name: '404',
    component: () => import('@/views/errors/404View.vue'),
    meta: { title: 'Pagina niet gevonden', hideLayout: true },
  },
  {
    path: '/500',
    name: '500',
    component: () => import('@/views/errors/500View.vue'),
    meta: { title: 'Er is iets misgegaan', hideLayout: true },
  },

  // Catch all route
  { path: '/:pathMatch(.*)*', redirect: '/404' },
]

export default routes
