<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { isFeatureEnabled } from '@/features'
import AppNavigationItem from '@/components/Layout/AppNavigationItem.vue'
import {
  Home01Icon,
  Calendar03Icon,
  MedicalFileIcon,
  FileExportIcon,
  UserGroupIcon,
  ClipboardIcon,
  AuditIcon,
} from '@hugeicons/core-free-icons'

const router = useRouter()
const authStore = useAuthStore()

const navigationItems = [
  { routeName: 'Home', label: 'Home', icon: Home01Icon },
  { routeName: 'Appointments', label: 'Afspraken', icon: Calendar03Icon },
  {
    routeName: 'NewAppointmentSpecialist',
    label: 'Eigen afspraak maken',
    icon: Calendar03Icon,
  },
  { routeName: 'MedicalFile', label: 'Medisch Dossier', icon: MedicalFileIcon },
  { routeName: 'Referrals', label: 'Verwijsbrieven', icon: FileExportIcon },
  { routeName: 'Patients', label: 'Patiënten', icon: UserGroupIcon },
  {
    routeName: 'MedicalResults',
    label: 'Onderzoeksuitslagen',
    icon: ClipboardIcon,
  },
  { routeName: 'AuditTrail', label: 'Audit trail', icon: AuditIcon },
]

const visibleNavigationItems = computed(() =>
  navigationItems.filter((item) => {
    const route = router.getRoutes().find((route) => route.name === item.routeName)

    if (!route) return false

    if (route.meta.feature && !isFeatureEnabled(route.meta.feature)) return false

    const allowedRoles = route.meta.roles

    if (!allowedRoles) return true

    return !!authStore.user && allowedRoles.includes(authStore.user.role)
  }),
)
</script>

<template>
  <nav id="main-navigation" aria-label="Hoofdnavigatie" class="h-full py-4 text-gray-900">
    <ul class="grid grid-cols-2 gap-1 px-2 sm:grid-cols-3 md:flex md:flex-col">
      <AppNavigationItem
        v-for="item in visibleNavigationItems"
        :key="item.routeName"
        :route-name="item.routeName"
        :icon="item.icon"
      >
        {{ item.label }}
      </AppNavigationItem>
    </ul>
  </nav>
</template>
